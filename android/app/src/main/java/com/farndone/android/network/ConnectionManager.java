package com.farndone.android.network;

import android.content.Context;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;

import androidx.annotation.NonNull;

import com.farndone.android.R;
import com.farndone.android.Settings;
import com.farndone.android.services.KeepAliveService;

import org.json.JSONException;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.TimeUnit;

import okhttp3.OkHttpClient;
import okhttp3.Request;
import okhttp3.Response;
import okhttp3.WebSocket;
import okhttp3.WebSocketListener;

/**
 * The ONE connection to the PC, shared by every screen (a "singleton").
 * Switching from Trackpad to Slides does not reconnect: all the screens use this object.
 *
 * Threads: OkHttp calls us on its own background thread. Every change is moved to the
 * main thread (mainThread.post), so the screens can update their views directly and
 * no lock is needed: all the fields below are only touched on the main thread.
 */
public final class ConnectionManager {

    public enum Status { DISCONNECTED, CONNECTING, WAITING_FOR_APPROVAL, CONNECTED }

    /** Screens implement this to redraw when anything changes (status, volume, delay...). */
    public interface Listener {
        void onConnectionChanged();
    }

    private static final String TAG = "FarNDone";
    private static final long PING_EVERY_MS = 2000;
    // After losing a working connection (Wi-Fi hiccup, PC restarting), we try again on our own
    private static final int MAX_RETRIES = 5;
    private static final long RETRY_AFTER_MS = 2000;

    private static ConnectionManager instance;

    /** Always the same object. It keeps the application context, never a screen (that would leak it). */
    public static synchronized ConnectionManager get(Context context) {
        if (instance == null) {
            instance = new ConnectionManager(context.getApplicationContext());
        }
        return instance;
    }

    private final Context appContext;
    private final SavedPcs savedPcs;
    private final Settings settings;
    private final OkHttpClient client;
    private final Handler mainThread = new Handler(Looper.getMainLooper());
    private final List<Listener> listeners = new ArrayList<>();

    private WebSocket socket;
    private Status status = Status.DISCONNECTED;
    private String host;
    private int port;
    private String pcName;
    private int errorMessage;        // a string resource, 0 = no error
    private int volume = -1;         // -1 = not known yet
    private boolean muted;
    private long latencyMs = -1;     // -1 = not measured yet
    private int pingId;
    private long pingSentAt;
    private boolean autoReconnectTried;
    private int retriesLeft;         // only > 0 after a connection that worked
    private boolean retrying;
    private boolean keepAliveRunning;

    private ConnectionManager(Context appContext) {
        this.appContext = appContext;
        savedPcs = new SavedPcs(appContext);
        settings = new Settings(appContext);
        client = new OkHttpClient.Builder()
                .connectTimeout(5, TimeUnit.SECONDS)
                // WebSocket keep-alive: also notices a PC that disappeared without saying goodbye
                .pingInterval(15, TimeUnit.SECONDS)
                .build();
    }

    // ----- What the screens can ask -----

    /** First pairing with the 6-digit code shown on the PC. */
    public void pair(String newHost, int newPort, String code) {
        stopRetrying();
        open(newHost, newPort, Protocol.authWithCode(code, deviceName()));
    }

    /** Reconnects to a PC paired before, with its saved token. */
    public void reconnect(SavedPc pc) {
        stopRetrying();
        open(pc.host, pc.port, Protocol.authWithToken(pc.token, deviceName()));
    }

    /** Once per app launch: reconnects to the last PC used ("Pair once, reconnect automatically"). */
    public void autoReconnect() {
        if (autoReconnectTried || status != Status.DISCONNECTED) {
            return;
        }
        autoReconnectTried = true;
        SavedPc last = savedPcs.mostRecent();
        if (last != null) {
            reconnect(last);
        }
    }

    public void disconnect() {
        stopRetrying();
        closeSocket();
        errorMessage = 0;
        setStatus(Status.DISCONNECTED);
    }

    /** Forgets a saved PC (and hangs up if it is the one we are connected to). */
    public void forget(SavedPc pc) {
        if (isCurrent(pc)) {
            disconnect();
        }
        savedPcs.remove(pc.host, pc.port);
        notifyListeners();
    }

    /** Sends a command to the PC. Returns false when not connected (nothing is sent). */
    public boolean send(String json) {
        return status == Status.CONNECTED && socket != null && socket.send(json);
    }

    public Status getStatus() {
        return status;
    }

    /** True if we are connected (or connecting) to this saved PC. */
    public boolean isCurrent(SavedPc pc) {
        return status != Status.DISCONNECTED && pc.isSameAddress(host, port);
    }

    public String getPcName() {
        return pcName;
    }

    public int getErrorMessage() {
        return errorMessage;
    }

    public int getVolume() {
        return volume;
    }

    public boolean isMuted() {
        return muted;
    }

    public long getLatencyMs() {
        return latencyMs;
    }

    public boolean isRetrying() {
        return retrying;
    }

    public List<SavedPc> getSavedPcs() {
        return savedPcs.all();
    }

    /** The "Keep connected" setting changed: start or stop the background service. */
    public void settingsChanged() {
        updateKeepAlive();
    }

    /** Screens add themselves in onStart and remove themselves in onStop. */
    public void addListener(Listener listener) {
        listeners.add(listener);
    }

    public void removeListener(Listener listener) {
        listeners.remove(listener);
    }

    // ----- Opening and closing -----

    private void open(String newHost, int newPort, String authMessage) {
        closeSocket();
        host = newHost;
        port = newPort;
        pcName = null;
        errorMessage = 0;
        volume = -1;
        latencyMs = -1;
        setStatus(Status.CONNECTING);

        Request request = new Request.Builder().url("ws://" + newHost + ":" + newPort + "/ws").build();
        socket = client.newWebSocket(request, new SocketListener(authMessage));
    }

    private void closeSocket() {
        mainThread.removeCallbacks(pingTick);
        if (socket != null) {
            socket.close(1000, "bye");
            socket = null;
        }
    }

    /** The connection is over (closed by the PC, Wi-Fi lost, PC not reachable...). */
    private void connectionEnded(int defaultError) {
        mainThread.removeCallbacks(pingTick);
        socket = null;

        // A connection that worked before is tried again on its own, unless the PC refused us
        SavedPc pc = savedPcs.find(host, port);
        if (errorMessage == 0 && retriesLeft > 0 && pc != null) {
            retriesLeft--;
            retrying = true;
            setStatus(Status.CONNECTING);
            mainThread.postDelayed(retryTick, RETRY_AFTER_MS);
            return;
        }

        retrying = false;
        // Keep a more precise error if the PC already sent one (authFail)
        if (errorMessage == 0) {
            errorMessage = defaultError;
        }
        setStatus(Status.DISCONNECTED);
    }

    private final Runnable retryTick = this::retryNow;

    private void retryNow() {
        SavedPc pc = savedPcs.find(host, port);
        if (pc == null) {
            stopRetrying();
            setStatus(Status.DISCONNECTED);
            return;
        }
        open(pc.host, pc.port, Protocol.authWithToken(pc.token, deviceName()));
    }

    private void stopRetrying() {
        mainThread.removeCallbacks(retryTick);
        retriesLeft = 0;
        retrying = false;
    }

    // ----- Messages from the PC -----

    private void handleMessage(String text) {
        JSONObject message;
        try {
            message = new JSONObject(text);
        } catch (JSONException e) {
            return; // not JSON: ignored
        }

        switch (message.optString("t")) {
            case "pairRequest":
                // Right code: the PC now shows "Allow this phone?"
                setStatus(Status.WAITING_FOR_APPROVAL);
                break;

            case "paired":
                pcName = message.optString("pc", host);
                savedPcs.save(new SavedPc(pcName, host, port, message.optString("token")));
                connected();
                break;

            case "authOk":
                pcName = message.optString("pc", host);
                savedPcs.markUsed(host, port);
                connected();
                break;

            case "authFail":
                String reason = message.optString("reason");
                errorMessage = errorFor(reason);
                stopRetrying();
                if ("badToken".equals(reason)) {
                    // The PC removed this phone: the saved token is useless now
                    savedPcs.remove(host, port);
                }
                notifyListeners(); // the PC closes the connection right after
                break;

            case "state":
                volume = message.optInt("volume", volume);
                muted = message.optBoolean("muted", muted);
                notifyListeners();
                break;

            case "pong":
                if (message.optInt("id", -1) == pingId) {
                    latencyMs = SystemClock.elapsedRealtime() - pingSentAt;
                    notifyListeners();
                }
                break;

            default:
                break; // unknown message: ignored (a newer PC may send more types)
        }
    }

    private void connected() {
        retriesLeft = MAX_RETRIES;
        retrying = false;
        setStatus(Status.CONNECTED);
        mainThread.removeCallbacks(pingTick);
        mainThread.post(pingTick);
    }

    /** Every 2 seconds: measures the delay shown as "Fedora · 12 ms". */
    private final Runnable pingTick = new Runnable() {
        @Override
        public void run() {
            pingId++;
            pingSentAt = SystemClock.elapsedRealtime();
            if (send(Protocol.ping(pingId))) {
                mainThread.postDelayed(this, PING_EVERY_MS);
            }
        }
    };

    private static int errorFor(String reason) {
        switch (reason) {
            case "badCode":
                return R.string.error_bad_code;
            case "expired":
                return R.string.error_expired;
            case "denied":
                return R.string.error_denied;
            case "badToken":
                return R.string.error_bad_token;
            case "tooManyAttempts":
                return R.string.error_too_many_attempts;
            default:
                return R.string.error_refused;
        }
    }

    private void setStatus(Status newStatus) {
        status = newStatus;
        updateKeepAlive();
        notifyListeners();
    }

    /**
     * The background service keeps the app alive while the screen is off.
     * It runs while connected (or trying to come back), only if the setting is on.
     */
    private void updateKeepAlive() {
        boolean shouldRun = settings.isKeepConnected() && (status == Status.CONNECTED || retrying);
        if (shouldRun && !keepAliveRunning) {
            keepAliveRunning = KeepAliveService.start(appContext);
        } else if (!shouldRun && keepAliveRunning) {
            KeepAliveService.stop(appContext);
            keepAliveRunning = false;
        }
    }

    private void notifyListeners() {
        // A copy: a listener may remove itself while we go through the list
        for (Listener listener : new ArrayList<>(listeners)) {
            listener.onConnectionChanged();
        }
    }

    private static String deviceName() {
        return Protocol.cleanDeviceName(Build.MODEL); // for example "Redmi Note 9 Pro"
    }

    // ----- OkHttp callbacks (background thread) -----

    /**
     * One listener per socket. Each callback moves to the main thread and first checks
     * "is this still the current socket?": events from an old connection are ignored.
     */
    private final class SocketListener extends WebSocketListener {

        private final String authMessage;

        SocketListener(String authMessage) {
            this.authMessage = authMessage;
        }

        @Override
        public void onOpen(@NonNull WebSocket webSocket, @NonNull Response response) {
            // The very first message: who we are (code or token)
            webSocket.send(authMessage);
        }

        @Override
        public void onMessage(@NonNull WebSocket webSocket, @NonNull String text) {
            mainThread.post(() -> {
                if (webSocket == socket) {
                    handleMessage(text);
                }
            });
        }

        @Override
        public void onClosing(@NonNull WebSocket webSocket, int code, @NonNull String reason) {
            // The PC says goodbye: we answer goodbye too
            webSocket.close(1000, null);
            mainThread.post(() -> {
                if (webSocket == socket) {
                    connectionEnded(status == Status.CONNECTED
                            ? R.string.error_connection_lost : R.string.error_refused);
                }
            });
        }

        @Override
        public void onFailure(@NonNull WebSocket webSocket, @NonNull Throwable error, Response response) {
            // Visible with "adb logcat -s FarNDone": the real reason (timeout, refused, HTTP 403...)
            Log.w(TAG, "Connection failed: " + error
                    + (response != null ? " (HTTP " + response.code() + ")" : ""));
            mainThread.post(() -> {
                if (webSocket == socket) {
                    connectionEnded(status == Status.CONNECTING && !retrying
                            ? R.string.error_unreachable : R.string.error_connection_lost);
                }
            });
        }
    }
}
