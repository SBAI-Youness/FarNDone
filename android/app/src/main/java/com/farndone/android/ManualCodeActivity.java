package com.farndone.android;

import android.os.Bundle;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.databinding.ActivityManualCodeBinding;

/**
 * Pairing without the camera: the user types the PC address, port and
 * 6-digit code shown in the desktop app. For now only the interface:
 * "Connect" is wired up in the connection step.
 */
public class ManualCodeActivity extends AppCompatActivity {

    private ActivityManualCodeBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityManualCodeBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.root, false);

        binding.btnBack.setOnClickListener(v -> finish());
        // TODO (connection step): check the fields and send address, port and code back to ConnectActivity
    }
}