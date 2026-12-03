package com.farndone.android;

import android.os.Bundle;
import android.widget.TextView;

import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;
import androidx.core.content.res.ResourcesCompat;

import com.farndone.android.databinding.ActivityMediaBinding;

/**
 * PC volume, media keys (previous / play-pause / next) and app settings.
 * For now only the interface: buttons and settings are wired up in a later step.
 */
public class MediaActivity extends AppCompatActivity {

    private ActivityMediaBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityMediaBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.MEDIA);

        // TODO (media step): real PC volume from the PC, and settings saved in SharedPreferences.
        // Sample values for now, so the screen looks like the design.
        showVolume(60);
        binding.tvCursorSpeed.setText(R.string.speed_medium);
        showOnOff(binding.tvNaturalScrolling, true);
        showOnOff(binding.tvKeepConnected, true);
    }

    private void showVolume(int percent) {
        binding.tvVolumePercent.setText(getString(R.string.media_volume_percent, percent));
        binding.progressVolume.setProgress(percent);
    }

    /** "On" = blue and semi-bold, "Off" = grey and regular (as in the design). */
    private void showOnOff(TextView value, boolean on) {
        value.setText(on ? R.string.setting_on : R.string.setting_off);
        value.setTextColor(ContextCompat.getColor(this, on ? R.color.accent : R.color.text_secondary));
        value.setTypeface(ResourcesCompat.getFont(this, on ? R.font.inter_semibold : R.font.inter_regular));
    }
}