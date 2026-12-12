package com.farndone.android.activities;

import android.app.Activity;
import android.content.Intent;
import android.os.Build;
import android.widget.TextView;

import androidx.core.content.ContextCompat;
import androidx.core.content.res.ResourcesCompat;

import com.farndone.android.R;
import com.farndone.android.databinding.ViewBottomNavBinding;

/**
 * Makes the bottom bar (view_bottom_nav.xml) work: highlights the current tab
 * and opens the other screens. Shared by the 4 main screens.
 */
public final class BottomNav {

    public static final int CONNECT = 0;
    public static final int TRACKPAD = 1;
    public static final int SLIDES = 2;
    public static final int MEDIA = 3;

    // Same order as the tabs in the bar
    private static final Class<?>[] SCREENS = {
            ConnectActivity.class,
            TrackpadActivity.class,
            PresentationActivity.class,
            MediaActivity.class
    };

    private BottomNav() {
    }

    public static void setup(Activity activity, ViewBottomNavBinding nav, int currentTab) {
        TextView[] tabs = {nav.tabConnect, nav.tabTrackpad, nav.tabSlides, nav.tabMedia};

        for (int i = 0; i < tabs.length; i++) {
            boolean selected = i == currentTab;
            tabs[i].setTextColor(ContextCompat.getColor(activity,
                    selected ? R.color.accent : R.color.text_secondary));
            tabs[i].setTypeface(ResourcesCompat.getFont(activity,
                    selected ? R.font.inter_semibold : R.font.inter_regular));

            Class<?> screen = SCREENS[i];
            tabs[i].setOnClickListener(v -> {
                if (screen == activity.getClass()) {
                    return;
                }
                activity.startActivity(new Intent(activity, screen));
                // Replace the current screen, so "Back" does not walk through every tab visited
                activity.finish();
                disableAnimation(activity);
            });
        }
    }

    /** Tabs switch instantly, like a real tab bar, instead of sliding like new screens. */
    @SuppressWarnings("deprecation")
    private static void disableAnimation(Activity activity) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            activity.overrideActivityTransition(Activity.OVERRIDE_TRANSITION_OPEN, 0, 0);
        } else {
            activity.overridePendingTransition(0, 0);
        }
    }
}