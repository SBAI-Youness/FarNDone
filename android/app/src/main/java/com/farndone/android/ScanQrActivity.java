package com.farndone.android;

import android.content.Intent;
import android.os.Bundle;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.databinding.ActivityScanQrBinding;

/**
 * Scans the QR code shown by the desktop app.
 * For now only the interface: the camera is added in a later step.
 */
public class ScanQrActivity extends AppCompatActivity {

    private ActivityScanQrBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityScanQrBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        // Dark screen: white status bar icons
        SystemBars.setup(this, binding.root, binding.root, true);

        binding.btnBack.setOnClickListener(v -> finish());
        binding.btnEnterManually.setOnClickListener(v ->
                startActivity(new Intent(this, ManualCodeActivity.class)));
    }
}