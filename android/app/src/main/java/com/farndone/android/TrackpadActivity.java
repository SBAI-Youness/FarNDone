package com.farndone.android;

import android.os.Bundle;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.databinding.ActivityTrackpadBinding;

/**
 * Turns the phone into a laptop touchpad: move, click, scroll, drag.
 * For now only the interface: touch gestures are added in the gesture step.
 */
public class TrackpadActivity extends AppCompatActivity {

    private ActivityTrackpadBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityTrackpadBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.TRACKPAD);

        // TODO (connection step): show the real PC name and delay, or "Not connected".
        // Sample values for now, so the screen looks like the design.
        binding.tvConnectionBadge.setText(getString(R.string.trackpad_badge, "Fedora", 12));
    }
}