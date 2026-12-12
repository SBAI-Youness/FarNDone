package com.farndone.android.activities;

import android.annotation.SuppressLint;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.WindowManager;
import android.widget.Toast;

import androidx.appcompat.app.AppCompatActivity;

import com.farndone.android.R;
import com.farndone.android.databinding.ActivityPresentationBinding;
import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.MessageParser;
import com.farndone.android.sensors.GyroscopePointer;

/**
 * Presentation remote: previous/next slide, start, black screen, end,
 * a timer, a slide counter and the gyroscope laser pointer.
 */
public class PresentationActivity extends AppCompatActivity {

    private ActivityPresentationBinding binding;
    private GyroscopePointer pointer;

    // ----- Timer and slide number -----
    // static: they survive switching tabs (each tab is a new screen object)
    private static long startTimeMs = 0;
    private static boolean timerRunning = false;
    private static int slideNumber = 1;

    // Runs on the main thread, because only the main thread may change the screen
    private final Handler timerHandler = new Handler(Looper.getMainLooper());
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
        // A remote must not go to sleep in the middle of a talk
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);

        pointer = new GyroscopePointer(this, ConnectionManager.get(this));

        binding.btnNext.setOnClickListener(v -> {
            send(MessageParser.SLIDE_NEXT);
            slideNumber++;
            showSlideNumber();
        });
        binding.btnPrevious.setOnClickListener(v -> {
            send(MessageParser.SLIDE_PREVIOUS);
            slideNumber = Math.max(1, slideNumber - 1);
            showSlideNumber();
        });
        binding.btnStart.setOnClickListener(v -> {
            send(MessageParser.SLIDE_START);
            slideNumber = 1;
            showSlideNumber();
            startTimer();
        });
        binding.btnBlackScreen.setOnClickListener(v -> send(MessageParser.SLIDE_BLACK));
        binding.btnEnd.setOnClickListener(v -> {
            send(MessageParser.SLIDE_END);
            resetTimer();
        });
        setupPointerButton();
        // The speaker notes stay a placeholder: protocol v1 has no message to send them from the PC
        showSlideNumber();
    }

    private void send(String command) {
        Remote.send(this, MessageParser.slide(command));
    }

    /**
     * The laser pointer works only while the button is held down:
     * finger down = gyroscope on, finger up = gyroscope off.
     */
    @SuppressLint("ClickableViewAccessibility") // holding is the action; a simple click would do nothing
    private void setupPointerButton() {
        binding.btnPointer.setOnTouchListener((view, event) -> {
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    if (!pointer.isAvailable()) {
                        Toast.makeText(this, R.string.pointer_no_gyroscope, Toast.LENGTH_LONG).show();
                    } else if (ConnectionManager.get(this).getStatus() != ConnectionManager.Status.CONNECTED) {
                        Toast.makeText(this, R.string.not_connected_toast, Toast.LENGTH_SHORT).show();
                    } else {
                        view.setPressed(true);
                        pointer.start();
                    }
                    return true;
                case MotionEvent.ACTION_UP:
                case MotionEvent.ACTION_CANCEL:
                    view.setPressed(false);
                    pointer.stop();
                    return true;
                default:
                    return true;
            }
        });
    }

    /** The PC does not tell the slide number: the phone counts Next and Previous itself. */
    private void showSlideNumber() {
        binding.tvSlideHeader.setText(getString(R.string.presentation_slide_header, slideNumber));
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
            binding.tvTimer.setText(R.string.presentation_timer_zero);
        }
    }

    @Override
    protected void onStop() {
        super.onStop();
        // Not visible: stop refreshing the text (the time keeps counting, it is calculated
        // from startTimeMs), and never leave the gyroscope running
        timerHandler.removeCallbacks(timerTick);
        pointer.stop();
    }
}