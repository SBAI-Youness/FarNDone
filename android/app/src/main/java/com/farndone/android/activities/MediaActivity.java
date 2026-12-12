package com.farndone.android.activities;

import android.os.Bundle;
import android.widget.TextView;

import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;
import androidx.core.content.res.ResourcesCompat;

import com.farndone.android.R;
import com.farndone.android.Settings;
import com.farndone.android.databinding.ActivityMediaBinding;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.MessageParser;

/**
 * PC volume, media keys (previous / play-pause / next) and the app settings.
 */
public class MediaActivity extends AppCompatActivity {

    private ActivityMediaBinding binding;
    private ConnectionManager connection;
    private Settings settings;
    private final ConnectionManager.Listener listener = this::showVolume;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityMediaBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.MEDIA);
        connection = ConnectionManager.get(this);
        settings = new Settings(this);

        // The PC answers volume commands with the new volume: the bar follows by itself
        binding.btnVolDown.setOnClickListener(v -> send(MessageParser.MEDIA_VOLUME_DOWN));
        binding.btnMute.setOnClickListener(v -> send(MessageParser.MEDIA_MUTE));
        binding.btnVolUp.setOnClickListener(v -> send(MessageParser.MEDIA_VOLUME_UP));
        binding.btnMediaPrevious.setOnClickListener(v -> send(MessageParser.MEDIA_PREVIOUS));
        binding.btnPlayPause.setOnClickListener(v -> send(MessageParser.MEDIA_PLAY_PAUSE));
        binding.btnMediaNext.setOnClickListener(v -> send(MessageParser.MEDIA_NEXT));

        setupSettings();
    }

    @Override
    protected void onStart() {
        super.onStart();
        connection.addListener(listener);
        showVolume();
    }

    @Override
    protected void onStop() {
        super.onStop();
        connection.removeListener(listener);
    }

    private void send(String command) {
        Remote.send(this, MessageParser.media(command));
    }

    /** The PC's volume, "Muted", or "–" when not connected. */
    private void showVolume() {
        int volume = connection.getVolume();
        boolean known = connection.getStatus() == ConnectionManager.Status.CONNECTED && volume >= 0;

        if (!known) {
            binding.tvVolumePercent.setText(R.string.media_volume_unknown);
            binding.progressVolume.setProgress(0);
        } else if (connection.isMuted()) {
            binding.tvVolumePercent.setText(R.string.media_volume_muted);
            binding.progressVolume.setProgress(0);
        } else {
            binding.tvVolumePercent.setText(getString(R.string.media_volume_percent, volume));
            binding.progressVolume.setProgress(volume);
        }
    }

    /** Each setting row is tapped to change it; the new value is saved at once. */
    private void setupSettings() {
        showSettings();
        binding.rowCursorSpeed.setOnClickListener(v -> {
            settings.setCursorSpeed(settings.getCursorSpeed().next());
            showSettings();
        });
        binding.rowNaturalScrolling.setOnClickListener(v -> {
            settings.setNaturalScrolling(!settings.isNaturalScrolling());
            showSettings();
        });
        binding.rowKeepConnected.setOnClickListener(v -> {
            settings.setKeepConnected(!settings.isKeepConnected());
            connection.settingsChanged(); // starts or stops the background service now
            showSettings();
        });
    }

    private void showSettings() {
        binding.tvCursorSpeed.setText(settings.getCursorSpeed().label);
        showOnOff(binding.tvNaturalScrolling, settings.isNaturalScrolling());
        showOnOff(binding.tvKeepConnected, settings.isKeepConnected());
    }

    /** "On" = blue and semi-bold, "Off" = grey and regular (as in the design). */
    private void showOnOff(TextView value, boolean on) {
        value.setText(on ? R.string.setting_on : R.string.setting_off);
        value.setTextColor(ContextCompat.getColor(this, on ? R.color.accent : R.color.text_secondary));
        value.setTypeface(ResourcesCompat.getFont(this, on ? R.font.inter_semibold : R.font.inter_regular));
    }
}