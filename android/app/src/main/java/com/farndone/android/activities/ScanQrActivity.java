package com.farndone.android.activities;

import android.Manifest;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.media.Image;
import android.os.Bundle;
import android.util.Log;

import androidx.activity.result.ActivityResultLauncher;
import androidx.activity.result.contract.ActivityResultContracts;
import androidx.annotation.OptIn;
import androidx.appcompat.app.AppCompatActivity;
import androidx.camera.core.CameraSelector;
import androidx.camera.core.ExperimentalGetImage;
import androidx.camera.core.ImageAnalysis;
import androidx.camera.core.ImageProxy;
import androidx.camera.core.Preview;
import androidx.camera.lifecycle.ProcessCameraProvider;
import androidx.core.content.ContextCompat;

import com.farndone.android.R;
import com.farndone.android.databinding.ActivityScanQrBinding;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.PairingInput;
import com.google.common.util.concurrent.ListenableFuture;
import com.google.mlkit.vision.barcode.BarcodeScanner;
import com.google.mlkit.vision.barcode.BarcodeScannerOptions;
import com.google.mlkit.vision.barcode.BarcodeScanning;
import com.google.mlkit.vision.barcode.common.Barcode;
import com.google.mlkit.vision.common.InputImage;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * Scans the QR code shown by the desktop app (farndone://192.168.1.42:8765/482913),
 * then pairs exactly like the manual screen.
 *
 * CameraX gives the camera images; ML Kit finds the QR code in them, on the phone
 * (no internet needed, no image leaves the phone).
 */
public class ScanQrActivity extends AppCompatActivity {

    private static final String TAG = "FarNDone";

    private ActivityScanQrBinding binding;
    private ConnectionManager connection;
    private final LocalNetworkPermission localNetwork = new LocalNetworkPermission(this);
    private final ConnectionManager.Listener listener = this::showProgress;

    // ML Kit looks only for QR codes (faster than trying every barcode type)
    private final BarcodeScanner scanner = BarcodeScanning.getClient(
            new BarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build());
    // The images are analysed on a background thread, so the preview never freezes
    private final ExecutorService analysisThread = Executors.newSingleThreadExecutor();

    private boolean pairingStarted = false;
    // The code that just failed: the camera still sees it, it must not be sent again and again
    // (each wrong try counts on the PC, and 5 lock the pairing for a minute)
    private String lastFailedCode;
    private String currentCode;

    private final ActivityResultLauncher<String> askCamera =
            registerForActivityResult(new ActivityResultContracts.RequestPermission(), granted -> {
                if (granted) {
                    startCamera();
                } else {
                    binding.tvScanStatus.setText(R.string.scan_camera_denied);
                }
            });

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityScanQrBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        // Dark screen: white status bar icons
        SystemBars.setup(this, binding.root, binding.root, true);
        connection = ConnectionManager.get(this);

        binding.btnBack.setOnClickListener(v -> finish());
        binding.btnEnterManually.setOnClickListener(v ->
                startActivity(new Intent(this, ManualCodeActivity.class)));

        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) {
            startCamera();
        } else {
            askCamera.launch(Manifest.permission.CAMERA);
        }
    }

    @Override
    protected void onStart() {
        super.onStart();
        connection.addListener(listener);
    }

    @Override
    protected void onStop() {
        super.onStop();
        connection.removeListener(listener);
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        scanner.close();
        analysisThread.shutdown();
    }

    /** Connects the camera to the preview (what we see) and to the analyser (what ML Kit reads). */
    private void startCamera() {
        ListenableFuture<ProcessCameraProvider> future = ProcessCameraProvider.getInstance(this);
        future.addListener(() -> {
            try {
                ProcessCameraProvider camera = future.get();

                Preview preview = new Preview.Builder().build();
                preview.setSurfaceProvider(binding.cameraPreview.getSurfaceProvider());

                // KEEP_ONLY_LATEST: if ML Kit is slower than the camera, old images are skipped
                ImageAnalysis analysis = new ImageAnalysis.Builder()
                        .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                        .build();
                analysis.setAnalyzer(analysisThread, this::analyse);

                camera.unbindAll();
                // Tied to this screen's lifecycle: the camera stops by itself when the screen is hidden
                camera.bindToLifecycle(this, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis);
            } catch (Exception e) {
                Log.w(TAG, "Camera not available: " + e);
                binding.tvScanStatus.setText(R.string.scan_camera_unavailable);
            }
        }, ContextCompat.getMainExecutor(this));
    }

    /** One camera image: ask ML Kit for QR codes in it. Runs on the analysis thread. */
    @OptIn(markerClass = ExperimentalGetImage.class)
    private void analyse(ImageProxy frame) {
        Image image = frame.getImage();
        if (image == null || pairingStarted) {
            frame.close();
            return;
        }
        InputImage input = InputImage.fromMediaImage(image, frame.getImageInfo().getRotationDegrees());
        scanner.process(input)
                .addOnSuccessListener(codes -> {
                    for (Barcode code : codes) {
                        onCodeFound(code.getRawValue());
                    }
                })
                // The frame must be closed, or the camera stops sending new ones
                .addOnCompleteListener(task -> frame.close());
    }

    /** A QR code was read (on the main thread: ML Kit's listeners run there). */
    private void onCodeFound(String text) {
        if (pairingStarted || text == null || text.equals(lastFailedCode)) {
            return;
        }
        PairingInput.Target target = PairingInput.parseQrCode(text);
        if (target == null) {
            binding.tvScanStatus.setText(R.string.scan_not_farndone);
            return;
        }
        pairingStarted = true;
        currentCode = text;
        localNetwork.run(() -> connection.pair(target.host, target.port, target.code));
    }

    private void showProgress() {
        if (!pairingStarted) {
            return;
        }
        if (connection.getStatus() == ConnectionManager.Status.CONNECTED) {
            PairingProgress.openTrackpad(this);
            return;
        }
        String message = PairingProgress.message(this, connection);
        if (connection.getStatus() == ConnectionManager.Status.DISCONNECTED) {
            // Failed: scan again, but not this same code
            lastFailedCode = currentCode;
            pairingStarted = false;
        }
        if (!message.isEmpty()) {
            binding.tvScanStatus.setText(message);
        }
    }
}