package com.farndone.android.activities;

import android.os.Bundle;
import android.view.View;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.R;
import com.farndone.android.databinding.ActivityManualCodeBinding;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.PairingInput;

/**
 * Pairing without the camera: the user types the PC address, port and
 * 6-digit code shown in the desktop app, then clicks Allow on the PC.
 */
public class ManualCodeActivity extends AppCompatActivity {

    private ActivityManualCodeBinding binding;
    private ConnectionManager connection;
    private final LocalNetworkPermission localNetwork = new LocalNetworkPermission(this);

    // Only react to the connection once THIS screen started a pairing
    private boolean pairingStarted = false;
    private final ConnectionManager.Listener listener = this::showProgress;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityManualCodeBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.root, false);
        connection = ConnectionManager.get(this);

        binding.btnBack.setOnClickListener(v -> finish());
        binding.btnConnect.setOnClickListener(v -> connect());
        // "Done" on the keyboard after the code = Connect
        binding.etCode.setOnEditorActionListener((v, actionId, event) -> {
            if (actionId == EditorInfo.IME_ACTION_DONE) {
                connect();
                return true;
            }
            return false;
        });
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

    /** Checks the 3 fields, then asks the PC to pair. */
    private void connect() {
        String address = binding.etAddress.getText().toString().trim();
        int port = PairingInput.parsePort(binding.etPort.getText().toString().trim());
        String code = binding.etCode.getText().toString().trim();

        boolean valid = true;
        if (!PairingInput.isValidAddress(address)) {
            binding.etAddress.setError(getString(R.string.manual_error_address));
            valid = false;
        }
        if (port < 0) {
            binding.etPort.setError(getString(R.string.manual_error_port));
            valid = false;
        }
        if (!PairingInput.isValidCode(code)) {
            binding.etCode.setError(getString(R.string.manual_error_code));
            valid = false;
        }
        if (!valid) {
            return;
        }

        hideKeyboard();
        localNetwork.run(() -> {
            pairingStarted = true;
            connection.pair(address, port, code);
        });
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
        binding.tvStatus.setText(message);
        binding.tvStatus.setVisibility(message.isEmpty() ? View.GONE : View.VISIBLE);
        // The button only works when nothing is in progress
        binding.btnConnect.setEnabled(connection.getStatus() == ConnectionManager.Status.DISCONNECTED);
    }

    private void hideKeyboard() {
        InputMethodManager keyboard = getSystemService(InputMethodManager.class);
        keyboard.hideSoftInputFromWindow(binding.getRoot().getWindowToken(), 0);
    }
}