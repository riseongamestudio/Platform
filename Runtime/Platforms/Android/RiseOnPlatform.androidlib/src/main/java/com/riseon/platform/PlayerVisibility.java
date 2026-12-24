package com.riseon.platform;

import android.app.Activity;
import android.app.ActivityManager;
import android.app.Application;
import android.content.ComponentName;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;

import java.util.Collections;
import java.util.IdentityHashMap;
import java.util.Set;

// Unity can pause while another screen in the same task is still visible.
// So observe the task itself, on the UI thread.
public final class PlayerVisibility implements Application.ActivityLifecycleCallbacks {
    public interface Listener {
        void changed(boolean away, long elapsedRealtimeMs);
    }

    private static PlayerVisibility current;
    private final Application application;
    private final Listener listener;
    private final Set<Activity> visible = Collections.newSetFromMap(new IdentityHashMap<>());
    private final ComponentName gameComponent;
    private final int taskId;
    private Activity game;
    private boolean away;
    private boolean replacing;

    public static void install(Activity game, Listener listener) {
        game.runOnUiThread(() -> {
            if (current != null) current.detach();
            if (game.isFinishing() || game.isDestroyed()) return;
            current = new PlayerVisibility(game, listener);
            game.getApplication().registerActivityLifecycleCallbacks(current);
        });
    }

    public static void uninstall(Listener listener) {
        new Handler(Looper.getMainLooper()).post(() -> {
            if (current != null && current.listener == listener) current.detach();
        });
    }

    private PlayerVisibility(Activity game, Listener listener) {
        this.game = game;
        this.listener = listener;
        this.application = game.getApplication();
        this.taskId = game.getTaskId();
        this.gameComponent = game.getComponentName();
        visible.add(game);
    }

    private void detach() {
        application.unregisterActivityLifecycleCallbacks(this);
        current = null;
        visible.clear();
        game = null;
        away = false;
        replacing = false;
    }

    private boolean isGameOnTop() {
        try {
            ActivityManager manager = application.getSystemService(ActivityManager.class);
            for (ActivityManager.AppTask task : manager.getAppTasks()) {
                ActivityManager.RecentTaskInfo info = task.getTaskInfo();
                if (info != null && info.id == taskId)
                    return gameComponent.equals(info.topActivity);
            }
        } catch (RuntimeException ignored) {
            // A task can disappear between enumeration and inspection.
        }
        return false;
    }

    @Override public void onActivityStarted(Activity activity) {
        if (replacing && taskId == activity.getTaskId() && gameComponent.equals(activity.getComponentName())) {
            game = activity;
            replacing = false;
        }
        visible.add(activity);
    }

    @Override public void onActivityStopped(Activity activity) {
        if (!visible.remove(activity) || activity != game || away || !visible.isEmpty()) return;
        if (activity.isChangingConfigurations() || activity.isFinishing() || !isGameOnTop()) return;
        away = true;
        listener.changed(true, SystemClock.elapsedRealtime());
    }

    @Override public void onActivityResumed(Activity activity) {
        visible.add(activity);
        if (!away || activity != game || activity.isFinishing() || activity.isChangingConfigurations()) return;
        away = false;
        listener.changed(false, SystemClock.elapsedRealtime());
    }

    @Override public void onActivityDestroyed(Activity activity) {
        visible.remove(activity);
        if (activity != game) return;
        replacing = activity.isChangingConfigurations();
        game = null;
        away = false;
    }

    @Override public void onActivityCreated(Activity activity, Bundle state) {}
    @Override public void onActivityPaused(Activity activity) {}
    @Override public void onActivitySaveInstanceState(Activity activity, Bundle state) {}
}
