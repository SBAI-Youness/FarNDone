package com.farndone.android.sensors;

import android.content.Context;
import android.hardware.Sensor;
import android.hardware.SensorEvent;
import android.hardware.SensorEventListener;
import android.hardware.SensorManager;

import com.farndone.android.network.ConnectionManager;
import com.farndone.android.network.MessageParser;

/**
 * The laser pointer: while the button is held, reads the gyroscope and moves the PC cursor.
 * The sensors are only on while the button is held (they use battery).
 *
 * Two sensors:
 * - the gyroscope says how fast the phone turns, around each of its own axes (x, y, z);
 * - the gravity sensor says which way is "down".
 * "Turning left or right" is a rotation around the vertical axis of the ROOM, not of the phone.
 * Projecting the rotation on the gravity direction gives it, however the phone is tilted.
 */
public final class GyroscopePointer implements SensorEventListener {

    private final SensorManager sensors;
    private final Sensor gyroscope;
    private final Sensor gravitySensor;
    private final ConnectionManager connection;
    private final GyroToCursor maths = new GyroToCursor();

    // Which way is up, in the phone's axes. Until the gravity sensor answers: phone held flat.
    private final float[] up = {0, 0, 1};
    private long lastTimestamp;
    // True between start() and stop(), so the PC is told "laser off" exactly once
    private boolean running;

    public GyroscopePointer(Context context, ConnectionManager connection) {
        this.sensors = context.getSystemService(SensorManager.class);
        this.gyroscope = sensors.getDefaultSensor(Sensor.TYPE_GYROSCOPE);
        this.gravitySensor = sensors.getDefaultSensor(Sensor.TYPE_GRAVITY);
        this.connection = connection;
    }

    /** Some cheap phones have no gyroscope. */
    public boolean isAvailable() {
        return gyroscope != null;
    }

    public void start() {
        if (gyroscope == null) {
            return;
        }
        maths.reset();
        lastTimestamp = 0;
        running = true;
        // The PC replaces its cursor with a red dot while the button is held
        connection.send(MessageParser.laser(true));
        // GAME = about 50 readings per second: smooth, without wasting battery
        sensors.registerListener(this, gyroscope, SensorManager.SENSOR_DELAY_GAME);
        if (gravitySensor != null) {
            sensors.registerListener(this, gravitySensor, SensorManager.SENSOR_DELAY_GAME);
        }
    }

    public void stop() {
        sensors.unregisterListener(this);
        if (running) {
            running = false;
            connection.send(MessageParser.laser(false));
        }
    }

    @Override
    public void onSensorChanged(SensorEvent event) {
        if (event.sensor.getType() == Sensor.TYPE_GRAVITY) {
            rememberUp(event.values);
            return;
        }

        // Gyroscope. The timestamp is in nanoseconds; the first reading only gives the starting time.
        if (lastTimestamp != 0) {
            float seconds = (event.timestamp - lastTimestamp) / 1_000_000_000f;
            float pitchRate = event.values[0];
            // Dot product = the part of the rotation that is around the "up" direction
            float yawRate = event.values[0] * up[0] + event.values[1] * up[1] + event.values[2] * up[2];
            int[] move = maths.update(pitchRate, yawRate, seconds);
            if (move[0] != 0 || move[1] != 0) {
                connection.send(MessageParser.pointer(move[0], move[1]));
            }
        }
        lastTimestamp = event.timestamp;
    }

    /** The gravity sensor measures the force holding the phone up: it points to the sky. */
    private void rememberUp(float[] gravity) {
        float length = (float) Math.sqrt(gravity[0] * gravity[0] + gravity[1] * gravity[1] + gravity[2] * gravity[2]);
        if (length > 1) { // ignore meaningless readings (free fall)
            up[0] = gravity[0] / length;
            up[1] = gravity[1] / length;
            up[2] = gravity[2] / length;
        }
    }

    @Override
    public void onAccuracyChanged(Sensor sensor, int accuracy) {
        // Not needed
    }
}