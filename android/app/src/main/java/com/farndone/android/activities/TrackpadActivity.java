package com.farndone.android.activities;

import android.annotation.SuppressLint;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.view.MotionEvent;
import android.view.ViewConfiguration;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.R;
import com.farndone.android.Settings;
import com.farndone.android.databinding.ActivityTrackpadBinding;
import com.farndone.android.gestures.ScrollConverter;
import com.farndone.android.gestures.TrackpadGestures;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.MessageParser;

/**
 * Turns the phone into a laptop touchpad: move, click, double click, drag, right click, scroll.
 * The gesture rules are in TrackpadGestures; this screen only feeds it the touches.
 */
public class TrackpadActivity extends AppCompatActivity {

    // One wheel step every 20 dp of finger movement
    private static final float SCROLL_STEP_DP = 20;

    private ActivityTrackpadBinding binding;
    private ConnectionManager connection;
    private Settings settings;
    private final ConnectionManager.Listener listener = this::showBadge;
    private final NotificationPermission notificationPermission = new NotificationPermission(this);
    private final Handler handler = new Handler(Looper.getMainLooper());

    private TrackpadGestures gestures;
    private ScrollConverter stripScroller;
    private float stripLastY;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityTrackpadBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.TRACKPAD);
        connection = ConnectionManager.get(this);
        settings = new Settings(this);

        float density = getResources().getDisplayMetrics().density;
        int touchSlop = ViewConfiguration.get(this).getScaledTouchSlop();
        gestures = new TrackpadGestures(new SendToPc(), new HandlerScheduler(), touchSlop, SCROLL_STEP_DP * density);
        stripScroller = new ScrollConverter(SCROLL_STEP_DP * density);

        setupTouchpad();
        setupScrollStrip();
        binding.btnLeftClick.setOnClickListener(v -> Remote.send(this, MessageParser.click(MessageParser.LEFT, 1)));
        binding.btnRightClick.setOnClickListener(v -> Remote.send(this, MessageParser.click(MessageParser.RIGHT, 1)));
    }

    @Override
    protected void onStart() {
        super.onStart();
        // The settings may have changed on the Media screen
        float density = getResources().getDisplayMetrics().density;
        gestures.setSpeed(settings.getCursorSpeed().pcPixelsPerDp / density);
        gestures.setNaturalScrolling(settings.isNaturalScrolling());

        connection.addListener(listener);
        showBadge();

        // Only the "Keep connected" service shows a notification
        if (settings.isKeepConnected()) {
            notificationPermission.askIfNeeded();
        }
    }

    @Override
    protected void onStop() {
        super.onStop();
        gestures.cancel(); // never leave the left button pressed on the PC
        connection.removeListener(listener);
    }

    /** "Fedora · 12 ms", "Connecting…" or "Not connected". */
    private void showBadge() {
        switch (connection.getStatus()) {
            case CONNECTED:
                long latency = connection.getLatencyMs();
                binding.tvConnectionBadge.setText(latency >= 0
                        ? getString(R.string.trackpad_badge, connection.getPcName(), latency)
                        : connection.getPcName());
                break;
            case CONNECTING:
            case WAITING_FOR_APPROVAL:
                binding.tvConnectionBadge.setText(connection.isRetrying()
                        ? R.string.badge_reconnecting : R.string.pc_connecting);
                break;
            default:
                binding.tvConnectionBadge.setText(R.string.trackpad_not_connected);
                break;
        }
    }

    /** Android touch events → the simple calls TrackpadGestures understands. */
    @SuppressLint("ClickableViewAccessibility") // a touchpad has no "click": the PC click is the accessible action
    private void setupTouchpad() {
        binding.touchpad.setOnTouchListener((view, event) -> {
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    gestures.onFirstFingerDown(event.getX(), event.getY(), event.getEventTime());
                    break;
                case MotionEvent.ACTION_POINTER_DOWN:
                    gestures.onFingerCountChanged(event.getPointerCount(), event.getX(0), event.getY(0));
                    break;
                case MotionEvent.ACTION_MOVE:
                    gestures.onMove(event.getPointerCount(), event.getX(0), event.getY(0));
                    break;
                case MotionEvent.ACTION_POINTER_UP:
                    // The finger leaving is still counted in this event: one less remains
                    int remaining = event.getPointerCount() - 1;
                    int stays = event.getActionIndex() == 0 ? 1 : 0;
                    gestures.onFingerCountChanged(remaining, event.getX(stays), event.getY(stays));
                    break;
                case MotionEvent.ACTION_UP:
                    gestures.onLastFingerUp(event.getEventTime());
                    break;
                case MotionEvent.ACTION_CANCEL:
                    gestures.cancel();
                    break;
                default:
                    break;
            }
            return true; // we handle every touch on the touchpad
        });
    }

    /** The narrow strip on the right: slide up or down to scroll. */
    @SuppressLint("ClickableViewAccessibility")
    private void setupScrollStrip() {
        binding.scrollStrip.setOnTouchListener((view, event) -> {
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    stripScroller.reset();
                    stripLastY = event.getY();
                    break;
                case MotionEvent.ACTION_MOVE:
                    int steps = stripScroller.toSteps(event.getY() - stripLastY, settings.isNaturalScrolling());
                    stripLastY = event.getY();
                    if (steps != 0) {
                        Remote.send(this, MessageParser.scroll(steps));
                    }
                    break;
                default:
                    break;
            }
            return true;
        });
    }

    /** What the gestures produce goes to the PC. */
    private final class SendToPc implements TrackpadGestures.Actions {
        @Override
        public void move(int dx, int dy) {
            Remote.send(TrackpadActivity.this, MessageParser.move(dx, dy));
        }

        @Override
        public void click(String button, int count) {
            Remote.send(TrackpadActivity.this, MessageParser.click(button, count));
        }

        @Override
        public void button(String button, boolean down) {
            Remote.send(TrackpadActivity.this, MessageParser.button(button, down));
        }

        @Override
        public void scroll(int steps) {
            Remote.send(TrackpadActivity.this, MessageParser.scroll(steps));
        }
    }

    /** The "click a bit later" timer of the gestures, done with the main thread's Handler. */
    private final class HandlerScheduler implements TrackpadGestures.Scheduler {
        @Override
        public void runLater(Runnable task, long delayMs) {
            handler.postDelayed(task, delayMs);
        }

        @Override
        public void cancel(Runnable task) {
            handler.removeCallbacks(task);
        }
    }
}