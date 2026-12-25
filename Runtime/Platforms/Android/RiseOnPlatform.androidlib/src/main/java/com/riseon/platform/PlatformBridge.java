package com.riseon.platform;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.DialogInterface;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.content.res.ColorStateList;
import android.content.res.Configuration;
import android.graphics.Color;
import android.net.Uri;
import android.os.Bundle;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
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

    private static final int CANCEL = 1;
    private static final int DESTRUCTIVE = 2;
    // Any number that other SDKs are unlikely to use; the answer is ignored.
    private static final int SHEET_REQUEST = 0x524F;

    // Touched on the UI thread only.
    private static final Map<Integer, AlertDialog> alerts = new HashMap<>();

    private PlatformBridge() { }

    public static boolean isDark(Context context) {
        return (context.getResources().getConfiguration().uiMode & Configuration.UI_MODE_NIGHT_MASK) == Configuration.UI_MODE_NIGHT_YES;
    }

    public static void showAlert(Activity activity, int id, String title, String message, String[] labels, int[] styles, boolean[] enabled, boolean list, Listener listener) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) {
                listener.onDone(-1, null);
                return;
            }
            int theme = isDark(activity) ? android.R.style.Theme_DeviceDefault_Dialog_Alert : android.R.style.Theme_DeviceDefault_Light_Dialog_Alert;
            AlertDialog.Builder builder = new AlertDialog.Builder(activity, theme).setTitle(title).setCancelable(false);
            if (list) showList(activity, builder, id, message, labels, styles, enabled, listener);
            else showRow(builder, id, message, labels, styles, enabled, listener);
        });
    }

    public static void dismissAlert(Activity activity, int id) {
        activity.runOnUiThread(() -> {
            AlertDialog dialog = alerts.remove(id);
            if (dialog != null) dialog.dismiss();
        });
    }

    private static void showRow(AlertDialog.Builder builder, int id, String message, String[] labels, int[] styles, boolean[] enabled, Listener listener) {
        int[] roles = new int[labels.length];
        boolean positive = false, negative = false, neutral = false;
        for (int i = 0; i < labels.length; i++) {
            if (styles[i] == CANCEL && !negative) roles[i] = DialogInterface.BUTTON_NEGATIVE;
            else if (styles[i] == DESTRUCTIVE && !neutral) roles[i] = DialogInterface.BUTTON_NEUTRAL;
            else if (!positive) roles[i] = DialogInterface.BUTTON_POSITIVE;
            else roles[i] = neutral ? DialogInterface.BUTTON_NEGATIVE : DialogInterface.BUTTON_NEUTRAL;

            DialogInterface.OnClickListener choose = choose(id, i, listener);
            if (roles[i] == DialogInterface.BUTTON_POSITIVE) {
                positive = true;
                builder.setPositiveButton(labels[i], choose);
            } else if (roles[i] == DialogInterface.BUTTON_NEGATIVE) {
                negative = true;
                builder.setNegativeButton(labels[i], choose);
            } else {
                neutral = true;
                builder.setNeutralButton(labels[i], choose);
            }
        }
        AlertDialog dialog = builder.setMessage(message).show();
        alerts.put(id, dialog);
        for (int i = 0; i < roles.length; i++) {
            Button button = dialog.getButton(roles[i]);
            button.setEnabled(enabled[i]);
            if (styles[i] == DESTRUCTIVE) warn(button);
        }
    }

    // The system places at most three buttons side by side, so a longer choice goes one under another. The cancel action keeps its usual place.
    private static void showList(Activity activity, AlertDialog.Builder builder, int id, String message, String[] labels, int[] styles, boolean[] enabled, Listener listener) {
        LinearLayout body = new LinearLayout(builder.getContext());
        body.setOrientation(LinearLayout.VERTICAL);
        int side = Math.round(24 * activity.getResources().getDisplayMetrics().density);
        body.setPadding(side, side / 3, side, 0);
        TextView text = new TextView(builder.getContext());
        text.setText(message);
        text.setTextAppearance(android.R.style.TextAppearance_DeviceDefault_Small);
        body.addView(text);
        ScrollView scroll = new ScrollView(builder.getContext());
        scroll.addView(body);

        int cancel = -1;
        for (int i = 0; i < labels.length; i++) {
            if (styles[i] == CANCEL) {
                cancel = i;
                builder.setNegativeButton(labels[i], choose(id, i, listener));
                continue;
            }
            int index = i;
            Button button = new Button(builder.getContext(), null, android.R.attr.buttonBarButtonStyle);
            button.setAllCaps(false);
            button.setText(labels[i]);
            button.setEnabled(enabled[i]);
            if (styles[i] == DESTRUCTIVE) warn(button);
            button.setOnClickListener(view -> {
                // A second tap can arrive before the dialog is gone.
                AlertDialog dialog = alerts.remove(id);
                if (dialog == null) return;
                dialog.dismiss();
                listener.onDone(index, null);
            });
            body.addView(button);
        }
        AlertDialog dialog = builder.setView(scroll).show();
        alerts.put(id, dialog);
        if (cancel >= 0) dialog.getButton(DialogInterface.BUTTON_NEGATIVE).setEnabled(enabled[cancel]);
    }

    // Material's error color, faded while the button is off.
    private static void warn(Button button) {
        int color = isDark(button.getContext()) ? Color.rgb(242, 184, 181) : Color.rgb(179, 38, 30);
        int[][] states = {{-android.R.attr.state_enabled}, {}};
        button.setTextColor(new ColorStateList(states, new int[] {color & 0x00FFFFFF | 0x61000000, color}));
    }

    private static DialogInterface.OnClickListener choose(int id, int index, Listener listener) {
        return (dialog, which) -> {
            alerts.remove(id);
            listener.onDone(index, null);
        };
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
