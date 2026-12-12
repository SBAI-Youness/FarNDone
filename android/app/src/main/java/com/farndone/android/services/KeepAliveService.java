package com.farndone.android.services;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.IBinder;
import android.util.Log;

import androidx.core.app.NotificationCompat;
import androidx.core.app.ServiceCompat;
import androidx.core.content.ContextCompat;

import com.farndone.android.activities.ConnectActivity;
import com.farndone.android.R;

/**
 * Keeps the connection alive while the phone screen is off (setting "Keep connected").
 *
 * Without it, Android may freeze or close the app a few minutes after the screen turns off,
 * which would cut the remote in the middle of a presentation. A "foreground service" tells
 * Android "the user is using this app right now"; in exchange, a notification is shown.
 *
 * It does no work itself: the connection lives in ConnectionManager. This service only
 * keeps the app process alive and important.
 */
public class KeepAliveService extends Service {

    private static final String TAG = "FarNDone";
    private static final String CHANNEL_ID = "connection";
    private static final int NOTIFICATION_ID = 1;

    /** Returns true if the service started. */
    public static boolean start(Context context) {
        try {
            ContextCompat.startForegroundService(context, new Intent(context, KeepAliveService.class));
            return true;
        } catch (IllegalStateException | SecurityException e) {
            // Android 12+ refuses to start it while the app is in the background: not fatal,
            // the connection still works, it is just not protected while the screen is off
            Log.w(TAG, "Keep-alive service not started: " + e);
            return false;
        }
    }

    public static void stop(Context context) {
        context.stopService(new Intent(context, KeepAliveService.class));
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        createChannel();
        int type = Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q
                ? ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE : 0;
        ServiceCompat.startForeground(this, NOTIFICATION_ID, buildNotification(), type);
        // NOT_STICKY: if Android kills the app anyway, do not restart the service alone
        // (without the app, there is no connection to keep)
        return START_NOT_STICKY;
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null; // nobody "binds" to this service: it is only started and stopped
    }

    private Notification buildNotification() {
        // Tapping the notification opens the app
        Intent open = new Intent(this, ConnectActivity.class);
        PendingIntent openApp = PendingIntent.getActivity(this, 0, open, PendingIntent.FLAG_IMMUTABLE);

        return new NotificationCompat.Builder(this, CHANNEL_ID)
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(getString(R.string.keep_alive_title))
                .setContentText(getString(R.string.keep_alive_text))
                .setContentIntent(openApp)
                .setOngoing(true)
                .setPriority(NotificationCompat.PRIORITY_LOW)
                .build();
    }

    /** Every notification belongs to a "channel" the user can turn off in the phone settings. */
    private void createChannel() {
        NotificationChannel channel = new NotificationChannel(CHANNEL_ID,
                getString(R.string.keep_alive_channel), NotificationManager.IMPORTANCE_LOW);
        getSystemService(NotificationManager.class).createNotificationChannel(channel);
    }
}