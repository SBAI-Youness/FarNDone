package com.farndone.android.activities;

import android.graphics.Color;
import android.view.View;

import androidx.activity.ComponentActivity;
import androidx.activity.EdgeToEdge;
import androidx.activity.SystemBarStyle;
import androidx.core.graphics.Insets;
import androidx.core.view.ViewCompat;
import androidx.core.view.WindowInsetsCompat;

import com.farndone.android.R;

/**
 * Since Android 15 apps are drawn behind the status bar and the navigation bar.
 * This helper adds just enough padding so no button ends up hidden under them
 * (or under the keyboard).
 */
public final class SystemBars {

    private SystemBars() {
    }

    /**
     * @param topView    gets padding for the status bar (usually the screen root)
     * @param bottomView gets padding for the navigation bar (the bottom nav, or the root)
     * @param darkScreen true for dark screens, so the bar icons are drawn in white
     */
    public static void setup(ComponentActivity activity, View topView, View bottomView, boolean darkScreen) {
        // Without this, a phone in dark mode would draw white icons on our light screens
        SystemBarStyle style = darkScreen
                ? SystemBarStyle.dark(Color.TRANSPARENT)
                : SystemBarStyle.light(Color.TRANSPARENT, Color.TRANSPARENT);
        EdgeToEdge.enable(activity, style, style);

        // Remember the padding from the XML, so we add to it instead of replacing it
        int topStart = topView.getPaddingTop();
        int bottomStart = bottomView.getPaddingBottom();

        View root = activity.findViewById(android.R.id.content);
        ViewCompat.setOnApplyWindowInsetsListener(root, (v, windowInsets) -> {
            Insets bars = windowInsets.getInsets(
                    WindowInsetsCompat.Type.systemBars() | WindowInsetsCompat.Type.displayCutout());

            // When the keyboard is open it is taller than the navigation bar:
            // use its height, so the buttons at the bottom move up above it
            int keyboard = windowInsets.getInsets(WindowInsetsCompat.Type.ime()).bottom;
            int bottom = Math.max(bars.bottom, keyboard);

            topView.setPadding(topView.getPaddingLeft(), topStart + bars.top,
                    topView.getPaddingRight(), topView.getPaddingBottom());
            bottomView.setPadding(bottomView.getPaddingLeft(), bottomView.getPaddingTop(),
                    bottomView.getPaddingRight(), bottomStart + bottom);
            return windowInsets;
        });
    }
}