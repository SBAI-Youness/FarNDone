package com.farndone.android;

import android.os.Bundle;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.databinding.ActivityPresentationBinding;

/**
 * Presentation remote: previous/next slide, start, black screen, end,
 * a timer, speaker notes and the gyroscope laser pointer.
 * For now only the interface: the buttons are wired up in a later step.
 */
public class PresentationActivity extends AppCompatActivity {

    private ActivityPresentationBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityPresentationBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.SLIDES);

        // TODO (presentation step): real timer and slide number (counted on the phone).
        // The speaker notes stay a placeholder: protocol v1 has no message to send them from the PC.
        // Sample values for now, so the screen looks like the design.
        binding.tvTimer.setText("12:40");
        binding.tvSlideHeader.setText(getString(R.string.presentation_slide_header, 3));
    }
}