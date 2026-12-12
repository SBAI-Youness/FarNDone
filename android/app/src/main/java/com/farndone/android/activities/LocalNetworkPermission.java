package com.farndone.android.activities;

import android.Manifest;
import android.content.pm.PackageManager;
import android.os.Build;
import android.widget.Toast;

import androidx.activity.result.ActivityResultLauncher;
import androidx.activity.result.contract.ActivityResultContracts;
import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;

import com.farndone.android.R;

/**
 * Since Android 17, an app must ask the user before talking to devices on the same Wi-Fi
 * (our PC). Without this permission the connection just times out.
 * Older Android versions do not have it: there, everything runs at once.
 *
 * Use: create it as a field of the screen, then wrap each connection in run(...).
 */
final class LocalNetworkPermission {

    private final AppCompatActivity activity;
    private final ActivityResultLauncher<String> askUser;
    private Runnable waitingAction; // what to do once the user says yes

    /** Must be created before the screen starts (a field is fine): Android requires it. */
    LocalNetworkPermission(AppCompatActivity activity) {
        this.activity = activity;
        askUser = activity.registerForActivityResult(new ActivityResultContracts.RequestPermission(), granted -> {
            Runnable action = waitingAction;
            waitingAction = null;
            if (!granted) {
                Toast.makeText(activity, R.string.error_local_network, Toast.LENGTH_LONG).show();
            } else if (action != null) {
                action.run();
            }
        });
    }

    /** Runs the action now if allowed, otherwise shows Android's question and runs it after "Allow". */
    void run(Runnable action) {
        if (isGranted()) {
            action.run();
        } else {
            waitingAction = action;
            askUser.launch(Manifest.permission.ACCESS_LOCAL_NETWORK);
        }
    }

    private boolean isGranted() {
        return Build.VERSION.SDK_INT < Build.VERSION_CODES.CINNAMON_BUN
                || ContextCompat.checkSelfPermission(activity, Manifest.permission.ACCESS_LOCAL_NETWORK)
                        == PackageManager.PERMISSION_GRANTED;
    }
}