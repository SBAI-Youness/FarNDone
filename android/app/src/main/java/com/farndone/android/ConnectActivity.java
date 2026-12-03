package com.farndone.android;

import android.content.Intent;
import android.os.Bundle;
import android.text.Spannable;
import android.text.SpannableString;
import android.text.style.ForegroundColorSpan;
import android.view.LayoutInflater;
import android.view.View;

import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.ContextCompat;
import androidx.core.content.res.ResourcesCompat;

import com.farndone.android.databinding.ActivityConnectBinding;
import com.farndone.android.databinding.ItemSavedPcBinding;

/**
 * First screen: scan a QR code to pair, choose Wi-Fi or Bluetooth,
 * or tap a saved PC to reconnect.
 */
public class ConnectActivity extends AppCompatActivity {

    private ActivityConnectBinding binding;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityConnectBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.CONNECT);

        colorLogo();
        binding.btnScanQr.setOnClickListener(v ->
                startActivity(new Intent(this, ScanQrActivity.class)));
        setupTransportSwitch();
        showSavedPcs();
    }

    /** Paints the "N" of FarNDone in blue, like the logo. */
    private void colorLogo() {
        SpannableString logo = new SpannableString(getString(R.string.app_name));
        int blue = ContextCompat.getColor(this, R.color.accent);
        logo.setSpan(new ForegroundColorSpan(blue), 3, 4, Spannable.SPAN_EXCLUSIVE_EXCLUSIVE);
        binding.tvLogo.setText(logo);
    }

    /** Only one of Wi-Fi / Bluetooth can be selected at a time. */
    private void setupTransportSwitch() {
        binding.btnWifi.setOnClickListener(v -> selectTransport(true));
        binding.btnBluetooth.setOnClickListener(v -> selectTransport(false));
    }

    private void selectTransport(boolean wifi) {
        // A checkable button flips itself on click, so we set both states explicitly
        binding.btnWifi.setChecked(wifi);
        binding.btnBluetooth.setChecked(!wifi);
    }

    /** Fills the "Saved PCs" list. */
    private void showSavedPcs() {
        // TODO (connection step): load the real saved PCs from SharedPreferences.
        // Sample data for now, so the screen looks like the design.
        String[] names = {"Fedora (Youness)", "Windows 11 (Taha)"};
        boolean[] online = {true, false};

        LayoutInflater inflater = getLayoutInflater();
        binding.listSavedPcs.removeAllViews();

        for (int i = 0; i < names.length; i++) {
            ItemSavedPcBinding item = ItemSavedPcBinding.inflate(inflater, binding.listSavedPcs, false);
            item.tvPcName.setText(names[i]);
            setStatus(item, online[i]);
            binding.listSavedPcs.addView(item.getRoot());
        }

        binding.tvNoSavedPcs.setVisibility(names.length == 0 ? View.VISIBLE : View.GONE);
    }

    /** Online = blue and semi-bold, Offline = grey and regular (as in the design). */
    private void setStatus(ItemSavedPcBinding item, boolean online) {
        item.tvPcStatus.setText(online ? R.string.pc_online : R.string.pc_offline);
        item.tvPcStatus.setTextColor(ContextCompat.getColor(this,
                online ? R.color.accent : R.color.text_muted));
        item.tvPcStatus.setTypeface(ResourcesCompat.getFont(this,
                online ? R.font.inter_semibold : R.font.inter_regular));
    }
}