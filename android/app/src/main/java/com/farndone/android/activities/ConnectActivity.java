package com.farndone.android.activities;

import android.content.Intent;
import android.os.Bundle;
import android.text.Spannable;
import android.text.SpannableString;
import android.text.style.ForegroundColorSpan;
import android.view.LayoutInflater;
import android.view.View;
import android.widget.Toast;

import androidx.appcompat.app.AlertDialog;
import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;
import androidx.core.content.res.ResourcesCompat;

import com.farndone.android.R;
import com.farndone.android.databinding.ActivityConnectBinding;
import com.farndone.android.databinding.ItemSavedPcBinding;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.SavedPc;

import java.util.List;

/**
 * First screen: scan a QR code to pair, or tap a saved PC to reconnect.
 * At launch it reconnects to the last PC used on its own.
 */
public class ConnectActivity extends AppCompatActivity {

    private ActivityConnectBinding binding;
    private ConnectionManager connection;
    private final ConnectionManager.Listener listener = this::onConnectionChanged;
    private final LocalNetworkPermission localNetwork = new LocalNetworkPermission(this);

    // The last error shown, so the same error does not pop up again each time the screen redraws
    private int lastErrorShown = 0;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityConnectBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.CONNECT);
        connection = ConnectionManager.get(this);

        colorLogo();
        binding.btnScanQr.setOnClickListener(v ->
                startActivity(new Intent(this, ScanQrActivity.class)));
        setupTransportSwitch();

        // "Pair once, reconnect automatically": the last PC used, once per app launch
        // (the permission is only asked if there is a PC to reconnect to)
        if (!connection.getSavedPcs().isEmpty()) {
            localNetwork.run(connection::autoReconnect);
        }
    }

    @Override
    protected void onStart() {
        super.onStart();
        connection.addListener(listener);
        lastErrorShown = connection.getErrorMessage(); // old errors are not shown again
        showSavedPcs();
    }

    @Override
    protected void onStop() {
        super.onStop();
        connection.removeListener(listener);
    }

    private void onConnectionChanged() {
        showSavedPcs();
        int error = connection.getErrorMessage();
        if (connection.getStatus() == ConnectionManager.Status.DISCONNECTED && error != 0 && error != lastErrorShown) {
            Toast.makeText(this, error, Toast.LENGTH_LONG).show();
        }
        lastErrorShown = error;
    }

    /** Paints the "N" of FarNDone in blue, like the logo. */
    private void colorLogo() {
        SpannableString logo = new SpannableString(getString(R.string.app_name));
        int blue = ContextCompat.getColor(this, R.color.accent);
        logo.setSpan(new ForegroundColorSpan(blue), 3, 4, Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
        binding.tvLogo.setText(logo);
    }

    /** Wi-Fi is the only connection the PC offers for now: Bluetooth explains itself and stays off. */
    private void setupTransportSwitch() {
        binding.btnWifi.setOnClickListener(v -> selectWifi());
        binding.btnBluetooth.setOnClickListener(v -> {
            selectWifi();
            Toast.makeText(this, R.string.bluetooth_not_available, Toast.LENGTH_LONG).show();
        });
    }

    private void selectWifi() {
        // A checkable button flips itself on click, so we set both states explicitly
        binding.btnWifi.setChecked(true);
        binding.btnBluetooth.setChecked(false);
    }

    /** Fills the "Saved PCs" list with the PCs this phone is paired with. */
    private void showSavedPcs() {
        List<SavedPc> pcs = connection.getSavedPcs();
        LayoutInflater inflater = getLayoutInflater();
        binding.listSavedPcs.removeAllViews();

        for (SavedPc pc : pcs) {
            ItemSavedPcBinding item = ItemSavedPcBinding.inflate(inflater, binding.listSavedPcs, false);
            item.tvPcName.setText(pc.name);
            showStatus(item, pc);
            item.getRoot().setOnClickListener(v -> onPcTapped(pc));
            item.getRoot().setOnLongClickListener(v -> {
                askToForget(pc);
                return true;
            });
            item.btnRemove.setOnClickListener(v -> askToForget(pc));
            binding.listSavedPcs.addView(item.getRoot());
        }

        binding.tvNoSavedPcs.setVisibility(pcs.isEmpty() ? View.VISIBLE : View.GONE);
    }

    private void onPcTapped(SavedPc pc) {
        if (connection.isCurrent(pc) && connection.getStatus() == ConnectionManager.Status.CONNECTED) {
            // Already connected: go and use it
            startActivity(new Intent(this, TrackpadActivity.class));
            finish();
        } else {
            localNetwork.run(() -> connection.reconnect(pc));
        }
    }

    /** Long press: forget this PC. To use it again, pair again with a new code. */
    private void askToForget(SavedPc pc) {
        new AlertDialog.Builder(this)
                .setTitle(getString(R.string.forget_pc_title, pc.name))
                .setMessage(R.string.forget_pc_message)
                .setPositiveButton(R.string.forget_pc_confirm, (dialog, which) -> connection.forget(pc))
                .setNegativeButton(android.R.string.cancel, null)
                .show();
    }

    /** Connected = blue and semi-bold; the others are grey and regular (as in the design). */
    private void showStatus(ItemSavedPcBinding item, SavedPc pc) {
        boolean current = connection.isCurrent(pc);
        boolean connected = current && connection.getStatus() == ConnectionManager.Status.CONNECTED;
        int text = connected ? R.string.pc_connected : current ? R.string.pc_connecting : R.string.pc_tap_to_connect;

        item.tvPcStatus.setText(text);
        item.tvPcStatus.setTextColor(ContextCompat.getColor(this,
                connected ? R.color.accent : R.color.text_muted));
        item.tvPcStatus.setTypeface(ResourcesCompat.getFont(this,
                connected ? R.font.inter_semibold : R.font.inter_regular));
    }
}