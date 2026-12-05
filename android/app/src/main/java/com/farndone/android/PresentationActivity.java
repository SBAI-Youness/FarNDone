package com.farndone.android;

import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.databinding.ActivityPresentationBinding;

/**
 * Presentation remote: previous/next slide, start, black screen, end,
 * a timer, speaker notes and the gyroscope laser pointer.
 * The timer works; the other buttons are wired up in a later step.
 */
public class PresentationActivity extends AppCompatActivity {

    private ActivityPresentationBinding binding;

    // ----- Timer -----
    // Runs on the main thread, because only the main thread may change the screen
    private final Handler timerHandler = new Handler(Looper.getMainLooper());
    private static long startTimeMs = 0;
    private static boolean timerRunning = false;

    // Updates the timer text, then asks to run again in one second
    private final Runnable timerTick = new Runnable() {
        @Override
        public void run() {
            showElapsedTime();
            timerHandler.postDelayed(this, 1000);
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        binding = ActivityPresentationBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());

        SystemBars.setup(this, binding.root, binding.bottomNav.getRoot(), false);
        BottomNav.setup(this, binding.bottomNav, BottomNav.SLIDES);

        binding.btnStart.setOnClickListener(v -> startTimer());
        binding.btnEnd.setOnClickListener(v -> resetTimer());

        // TODO (presentation step): slide number counted on the phone.
        // The speaker notes stay a placeholder: protocol v1 has no message to send them from the PC.
        // Sample value for now, so the screen looks like the design.
        binding.tvSlideHeader.setText(getString(R.string.presentation_slide_header, 3));
    }

    /** Start: the timer counts from 00:00. Pressing Start again restarts it, like the presentation. */
    private void startTimer() {
        // We remember WHEN we started instead of adding 1 every second:
        // a tick can arrive a little late, but the real elapsed time is always right
        startTimeMs = SystemClock.elapsedRealtime();
        timerRunning = true;
        timerHandler.removeCallbacks(timerTick);
        timerHandler.post(timerTick);
    }

    /** End: the timer stops and goes back to 00:00. */
    private void resetTimer() {
        timerRunning = false;
        timerHandler.removeCallbacks(timerTick);
        binding.tvTimer.setText(R.string.presentation_timer_zero);
    }

    private void showElapsedTime() {
        long seconds = (SystemClock.elapsedRealtime() - startTimeMs) / 1000;
        binding.tvTimer.setText(getString(R.string.presentation_timer, seconds / 60, seconds % 60));
    }

    @Override
    protected void onStart() {
        super.onStart();
        if (timerRunning) {
            // Back on screen: show the right time right away and continue ticking
            timerHandler.removeCallbacks(timerTick);
            timerHandler.post(timerTick);
        } else {
            // Not started (or ended): show 00:00
            binding.tvTimer.setText(R.string.presentation_timer_zero);
        }
    }

    @Override
    protected void onStop() {
        super.onStop();
        // Not visible: no need to refresh the text. The time keeps counting anyway,
        // because it is calculated from startTimeMs.
        timerHandler.removeCallbacks(timerTick);
    }
}