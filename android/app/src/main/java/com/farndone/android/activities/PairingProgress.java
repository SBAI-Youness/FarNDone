package com.farndone.android.activities;

import android.app.Activity;
import android.content.Intent;

import com.farndone.android.R;
import com.farndone.android.network.ConnectionManager;

/**
 * What the two pairing screens (QR code and manual code) show while pairing,
 * written once for both.
 */
final class PairingProgress {

    private PairingProgress() {
    }

    /** The text to show under the camera or the fields, or "" for nothing. */
    static String message(Activity activity, ConnectionManager connection) {
        switch (connection.getStatus()) {
            case CONNECTING:
                return activity.getString(R.string.status_connecting);
            case WAITING_FOR_APPROVAL:
                return activity.getString(R.string.status_waiting_approval);
            case DISCONNECTED:
                int error = connection.getErrorMessage();
                return error != 0 ? activity.getString(error) : "";
            default:
                return "";
        }
    }

    /**
     * Paired: go straight to the trackpad. CLEAR_TASK removes the pairing screens,
     * so "Back" does not come back to them.
     */
    static void openTrackpad(Activity activity) {
        Intent intent = new Intent(activity, TrackpadActivity.class);
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
        activity.startActivity(intent);
    }
}