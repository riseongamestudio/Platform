package com.riseon.platform;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.content.res.Configuration;
import android.net.Uri;
import android.os.Bundle;
import java.io.File;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Map;
import java.util.Set;

/** Dialogs and pages for the C# side. Every listener is called once, on the UI thread. */
public final class PlatformBridge {
    public interface Listener {
        /**
         * @param value For a dialog, the chosen action, or -1 while there is no screen to show it on.
         * @param error Why nothing opened. Null when the player is back.
         */
        void onDone(int value, String error);
    }

    // Any number that other SDKs are unlikely to use; the answer is ignored.
    private static final int SHEET_REQUEST = 0x524F;

    // Touched on the UI thread only.
    private static final Map<Integer, MaterialAlert> alerts = new HashMap<>();

    private PlatformBridge() { }

    public static boolean isDark(Context context) {
        return (context.getResources().getConfiguration().uiMode & Configuration.UI_MODE_NIGHT_MASK) == Configuration.UI_MODE_NIGHT_YES;
    }

    public static String[] systemFont(boolean medium) {
        if (android.os.Build.VERSION.SDK_INT < 31) return new String[0];
        android.graphics.Paint paint = new android.graphics.Paint();
        paint.setTypeface(android.graphics.Typeface.create(medium ? "sans-serif-medium" : "sans-serif", android.graphics.Typeface.NORMAL));
        android.graphics.fonts.Font font = android.graphics.text.TextRunShaper.shapeTextRun("A", 0, 1, 0, 1, 0, 0, false, paint).getFont(0);
        File file = font.getFile();
        if (file == null) throw new IllegalStateException("The system sans-serif has no readable font file.");
        return new String[] { file.getAbsolutePath(), Integer.toString(font.getTtcIndex()) };
    }

    public static float[] textMetrics(Context context, float size, float line) {
        android.util.DisplayMetrics metrics = context.getResources().getDisplayMetrics();
        return new float[] { metrics.density,
            android.util.TypedValue.applyDimension(android.util.TypedValue.COMPLEX_UNIT_SP, size, metrics) / metrics.density,
            android.util.TypedValue.applyDimension(android.util.TypedValue.COMPLEX_UNIT_SP, line, metrics) / metrics.density };
    }

    public static int[] colors(Context context, int[] light, int[] dark) {
        return MaterialColors.read(context, light, dark);
    }

    /** @param order The actions from the end of the row to its start, or null for a column. */
    public static void showAlert(Activity activity, int id, String title, String message, String[] labels, int[] styles, boolean[] enabled, int[] order, int[] light, int[] dark, Listener listener) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) {
                listener.onDone(-1, null);
                return;
            }
            MaterialAlert dialog = new MaterialAlert(activity, title, message, labels, styles, enabled, order, light, dark, listener, () -> alerts.remove(id));
            alerts.put(id, dialog);
            dialog.show();
        });
    }

    public static void dismissAlert(Activity activity, int id) {
        activity.runOnUiThread(() -> {
            MaterialAlert dialog = alerts.remove(id);
            if (dialog != null) dialog.dismiss();
        });
    }

    /** Shows the page in the browser's own screen over the game, or in the browser when it has none. */
    public static void openWebPage(Activity activity, String url, Listener listener) {
        open(activity, listener, "No browser on this device opens the page.", () -> {
            Uri page = Uri.parse(url);
            String browser = tabBrowser(activity.getPackageManager());
            if (browser != null) {
                // The session key, even empty, is what asks for the screen over the game.
                Bundle session = new Bundle();
                session.putBinder("android.support.customtabs.extra.SESSION", null);
                if (start(activity, view(page).setPackage(browser).putExtras(session))) return true;
            }
            return start(activity, view(page));
        });
    }

    /**
     * Opens the game's Google Play page as Google's inline install sheet.
     * Google shows it right over the few games that qualify, and over Google Play's home screen for the others, where the player presses Back twice.
     * A Google Play older than 40.4 does not know the sheet and gets the plain page, where Back can show its home screen before the game.
     */
    public static void openStorePage(Activity activity, Listener listener) {
        open(activity, listener, "This device has no app that opens the game's Google Play page.", () -> {
            String game = activity.getPackageName();
            if (startSheet(activity, new Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/d?id=" + game))
                    .setPackage("com.android.vending").putExtra("overlay", true).putExtra("callerId", game))) return true;
            Uri page = Uri.parse("https://play.google.com/store/apps/details?id=" + game);
            // Google Play by name, so a phone with several stores or browsers does not ask the player which one to use.
            return start(activity, new Intent(Intent.ACTION_VIEW, page).setPackage("com.android.vending"))
                    || start(activity, view(page));
        });
    }

    /** Android's own way to start an app afresh. Files are safe; preferences that are still being written would be lost with the process. */
    public static void restart(Activity activity) {
        Set<String> names = new HashSet<>();
        names.add(activity.getPackageName() + ".v2.playerprefs"); // Unity's, which may have no file yet.
        String[] files = new File(activity.getDataDir(), "shared_prefs").list();
        if (files != null) for (String file : files) if (file.endsWith(".xml")) names.add(file.substring(0, file.length() - 4));
        // commit() also waits for every apply() before it.
        for (String name : names) activity.getSharedPreferences(name, Context.MODE_PRIVATE).edit().commit();

        Intent launch = activity.getPackageManager().getLaunchIntentForPackage(activity.getPackageName());
        activity.startActivity(Intent.makeRestartActivityTask(launch.getComponent()));
        Runtime.getRuntime().exit(0);
    }

    /** Waits for the player to leave for a screen that other code opens, and to come back. */
    public static void watchTrip(Activity activity, Listener listener) {
        activity.runOnUiThread(() -> new PlayerTrip(activity, () -> listener.onDone(0, null)));
    }

    private interface Opener {
        boolean open();
    }

    private static void open(Activity activity, Listener listener, String error, Opener opener) {
        activity.runOnUiThread(() -> {
            PlayerTrip trip = new PlayerTrip(activity, () -> listener.onDone(0, null));
            if (opener.open()) return;
            trip.cancel();
            listener.onDone(0, error);
        });
    }

    private static Intent view(Uri page) {
        return new Intent(Intent.ACTION_VIEW, page).addCategory(Intent.CATEGORY_BROWSABLE);
    }

    // Google Play reads who asks from a call for a result. Nobody waits for the result itself.
    private static boolean startSheet(Activity activity, Intent intent) {
        try {
            activity.startActivityForResult(intent, SHEET_REQUEST);
            return true;
        } catch (ActivityNotFoundException | SecurityException error) {
            return false;
        }
    }

    private static boolean start(Activity activity, Intent intent) {
        try {
            activity.startActivity(intent);
            return true;
        } catch (ActivityNotFoundException | SecurityException error) {
            return false;
        }
    }

    // The player's own browser when it can show a page over the game, else Chrome, else any that can.
    private static String tabBrowser(PackageManager packages) {
        Intent web = view(Uri.parse("https://www.example.com"));
        ResolveInfo own = packages.resolveActivity(web, PackageManager.MATCH_DEFAULT_ONLY);
        String result = null;
        for (ResolveInfo browser : packages.queryIntentServices(new Intent("android.support.customtabs.action.CustomTabsService"), 0)) {
            String name = browser.serviceInfo.packageName;
            if (own != null && name.equals(own.activityInfo.packageName)) return name;
            if (result == null || name.equals("com.android.chrome")) result = name;
        }
        return result;
    }
}
