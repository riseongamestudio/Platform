package com.riseon.platform;

import android.app.Activity;
import android.app.Application;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;

/** One visit to a screen above the game, from the moment before it opens until the game is in front again. */
final class PlayerTrip implements Application.ActivityLifecycleCallbacks {
    // A screen that did not cover the game by now never will.
    private static final int OPEN_LIMIT = 5000;

    private final Activity game;
    private final Runnable back;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private boolean covered;
    private boolean ended;

    PlayerTrip(Activity game, Runnable back) {
        this.game = game;
        this.back = back;
        game.getApplication().registerActivityLifecycleCallbacks(this);
        handler.postDelayed(() -> { if (!covered) end(); }, OPEN_LIMIT);
    }

    void cancel() {
        if (ended) return;
        ended = true;
        handler.removeCallbacksAndMessages(null);
        game.getApplication().unregisterActivityLifecycleCallbacks(this);
    }

    private void end() {
        if (ended) return;
        cancel();
        back.run();
    }

    @Override public void onActivityPaused(Activity activity) { if (activity == game) covered = true; }
    @Override public void onActivityResumed(Activity activity) { if (activity == game && covered) end(); }
    @Override public void onActivityDestroyed(Activity activity) { if (activity == game) end(); }
    @Override public void onActivityCreated(Activity activity, Bundle state) { }
    @Override public void onActivityStarted(Activity activity) { }
    @Override public void onActivityStopped(Activity activity) { }
    @Override public void onActivitySaveInstanceState(Activity activity, Bundle state) { }
}
