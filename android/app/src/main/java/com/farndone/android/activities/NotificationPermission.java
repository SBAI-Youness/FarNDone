package com.farndone.android.activities;

import android.Manifest;
import android.content.pm.PackageManager;
import android.os.Build;

import androidx.activity.result.ActivityResultLauncher;
import androidx.activity.result.contract.ActivityResultContracts;
import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;

import com.farndone.android.network.ConnectionManager;
import com.farndone.android.services.KeepAliveService;

/**
 * Since Android 13, an app must ask before showing notifications (ours says "connected").
 * It is optional: if the user refuses, everything still works, only the notification is hidden.
 *
 * Use: create it as a field of the screen, then call askIfNeeded().
 */
final class NotificationPermission {

    private final AppCompatActivity activity;
    private final ActivityResultLauncher<String> askUser;

    /** Must be created before the screen starts (a field is fine): Android requires it. */
    NotificationPermission(AppCompatActivity activity) {
        this.activity = activity;
        askUser = activity.registerForActivityResult(new ActivityResultContracts.RequestPermission(), granted -> {
            // The service started before the answer, so its notification was hidden: show it now
            if (granted && isConnected()) {
                KeepAliveService.start(activity);
            }
        });
    }

    /** Asks only while connected: that is when the notification is useful, and the user sees why. */
    void askIfNeeded() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU || !isConnected() || isGranted()) {
            return;
        }
        // "Should show rationale" = the user already said no once: we do not insist
        if (!activity.shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS)) {
            askUser.launch(Manifest.permission.POST_NOTIFICATIONS);
        }
    }

    private boolean isConnected() {
        return ConnectionManager.get(activity).getStatus() == ConnectionManager.Status.CONNECTED;
    }

    private boolean isGranted() {
        return ContextCompat.checkSelfPermission(activity, Manifest.permission.POST_NOTIFICATIONS)
                == PackageManager.PERMISSION_GRANTED;
    }
}