package com.farndone.android.activities;

import android.content.Context;
import android.os.SystemClock;
import android.widget.Toast;

import com.farndone.android.R;
import com.farndone.android.network.ConnectionManager;

/**
 * What the buttons use to send a command: sends it, or tells the user why nothing happened.
 */
final class Remote {

    // A finger on the trackpad sends dozens of messages per second: one "Not connected" is enough
    private static final long TOAST_EVERY_MS = 3000;
    private static long lastToast;

    private Remote() {
    }

    static void send(Context context, String json) {
        if (ConnectionManager.get(context).send(json)) {
            return;
        }
        long now = SystemClock.elapsedRealtime();
        if (now - lastToast > TOAST_EVERY_MS) {
            lastToast = now;
            Toast.makeText(context, R.string.not_connected_toast, Toast.LENGTH_SHORT).show();
        }
    }
}