package com.riseon.platform;

import android.animation.ValueAnimator;
import android.app.Activity;
import android.app.Dialog;
import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.InsetDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.view.animation.PathInterpolator;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.util.Arrays;
import java.util.ArrayList;

/** Material owns the window; this view owns every visible dimension and color. */
final class MaterialAlert extends Dialog {
    private final Activity activity;
    private final int[] light;
    private final int[] dark;
    private final String[] labels;
    private final int[] styles;
    private final boolean[] enabled;
    private final int[] order;
    private final PlatformBridge.Listener listener;
    private final Runnable removed;
    private final String title;
    private final String message;
    private LinearLayout card;
    private ScrollView scroll;
    private int[] palette;
    private int lastWidth;
    private int lastHeight;
    private float lastFontScale;
    private boolean answered;

    MaterialAlert(Activity activity, String title, String message, String[] labels, int[] styles, boolean[] enabled,
                  int[] order, int[] light, int[] dark, PlatformBridge.Listener listener, Runnable removed) {
        super(activity, PlatformBridge.isDark(activity) ? android.R.style.Theme_Material_Dialog_NoActionBar : android.R.style.Theme_Material_Light_Dialog_NoActionBar);
        this.activity = activity;
        this.title = title;
        this.message = message;
        this.labels = labels;
        this.styles = styles;
        this.enabled = enabled;
        this.order = order;
        this.light = light;
        this.dark = dark;
        this.listener = listener;
        this.removed = removed;
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        setCancelable(false);
        setCanceledOnTouchOutside(false);
        View game = activity.getWindow().getDecorView();
        // The game's window tells about turning and resizing; the card itself about the theme, wallpaper colours and font size.
        View.OnLayoutChangeListener resized = (view, l, t, r, b, ol, ot, or, ob) -> { if (r - l != or - ol || b - t != ob - ot) view.post(this::refresh); };
        game.addOnLayoutChangeListener(resized);
        setOnDismissListener(dialog -> {
            game.removeOnLayoutChangeListener(resized);
            removed.run();
        });
    }

    @Override public void show() {
        super.show();
        Window window = getWindow();
        window.setBackgroundDrawableResource(android.R.color.transparent);
        window.setElevation(0);
        window.getDecorView().setElevation(0);
        WindowManager.LayoutParams attributes = window.getAttributes();
        attributes.gravity = Gravity.CENTER;
        attributes.dimAmount = 0.6f;
        window.setAttributes(attributes);
        window.addFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
        refresh();
    }

    private void refresh() {
        if (!isShowing()) return;
        android.util.DisplayMetrics metrics = activity.getResources().getDisplayMetrics();
        android.graphics.Rect bounds = new android.graphics.Rect();
        getWindow().getDecorView().getWindowVisibleDisplayFrame(bounds);
        int availableWidth = bounds.width() > 0 ? bounds.width() : metrics.widthPixels;
        int availableHeight = bounds.height() > 0 ? bounds.height() : metrics.heightPixels;
        int width = Math.min(dp(560), Math.max(0, availableWidth - dp(48)));
        int height = Math.max(0, availableHeight - dp(48));
        float fontScale = activity.getResources().getConfiguration().fontScale;
        int[] current = MaterialColors.read(activity, light, dark);
        if (card == null || lastWidth != width || lastHeight != height || lastFontScale != fontScale || !Arrays.equals(current, palette)) {
            int y = scroll == null ? 0 : scroll.getScrollY();
            palette = current;
            lastWidth = width;
            lastHeight = height;
            lastFontScale = fontScale;
            build(width, height);
            scroll.post(() -> scroll.scrollTo(0, y));
        }
    }

    private void build(int width, int height) {
        card = new LinearLayout(getContext()) {
            @Override protected void onMeasure(int w, int h) {
                super.onMeasure(w, MeasureSpec.makeMeasureSpec(height, MeasureSpec.AT_MOST));
            }

            @Override protected void onConfigurationChanged(android.content.res.Configuration value) {
                super.onConfigurationChanged(value);
                post(MaterialAlert.this::refresh);
            }
        };
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(24), dp(24), dp(24), dp(24));
        card.setBackground(shape(palette[0], 28));
        card.setClipToOutline(true);
        card.setElevation(0);
        card.setLayoutDirection(activity.getResources().getConfiguration().getLayoutDirection());
        LinearLayout text = new LinearLayout(getContext());
        text.setOrientation(LinearLayout.VERTICAL);
        if (!title.isEmpty()) {
            TextView heading = text(title, 24, 32, palette[1]);
            if (android.os.Build.VERSION.SDK_INT >= 28) heading.setAccessibilityHeading(true);
            text.addView(heading);
        }
        if (!message.isEmpty()) {
            TextView body = text(message, 14, 20, palette[2]);
            LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(-1, -2);
            params.topMargin = title.isEmpty() ? 0 : dp(16);
            text.addView(body, params);
        }
        scroll = new ScrollView(getContext());
        scroll.setFillViewport(false);
        scroll.addView(text, new ScrollView.LayoutParams(-1, -2));
        card.addView(scroll, new LinearLayout.LayoutParams(-1, -2, 1));
        LinearLayout actions = new LinearLayout(getContext());
        LinearLayout.LayoutParams actionParams = new LinearLayout.LayoutParams(-1, -2);
        actionParams.topMargin = dp(24);
        card.addView(actions, actionParams);
        ArrayList<Integer> indices = new ArrayList<>();
        if (order != null) for (int i = order.length - 1; i >= 0; i--) indices.add(order[i]);
        else for (int i = 0; i < labels.length; i++) indices.add(i);
        int main = order != null ? order[0] : findMain();
        float needed = dp(8) * (labels.length - 1);
        for (String label : labels) {
            TextView measure = text(label, 14, 20, palette[1]);
            measure.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
            needed += Math.max(dp(48), measure.getPaint().measureText(label) + dp(48));
        }
        boolean stacked = order == null || labels.length > 3 || needed > width - dp(48);
        if (stacked) {
            indices.clear();
            indices.add(main);
            for (int i = 0; i < labels.length; i++) if (i != main && styles[i] != 1) indices.add(i);
            for (int i = 0; i < labels.length; i++) if (i != main && styles[i] == 1) indices.add(i);
        }
        actions.setOrientation(stacked ? LinearLayout.VERTICAL : LinearLayout.HORIZONTAL);
        actions.setGravity(Gravity.END);
        int cancel = -1;
        for (int i = 0; i < styles.length; i++) if (styles[i] == 1) cancel = i;
        LinearLayout choices = null;
        if (stacked && labels.length > 3) {
            final int maxChoices = Math.max(dp(48), height - dp(48 + 24 + 68 + (cancel >= 0 ? 96 : 48)));
            ScrollView choiceScroll = new ScrollView(getContext()) {
                @Override protected void onMeasure(int w, int h) {
                    super.onMeasure(w, MeasureSpec.makeMeasureSpec(maxChoices, MeasureSpec.AT_MOST));
                }
            };
            choices = new LinearLayout(getContext());
            choices.setOrientation(LinearLayout.VERTICAL);
            choiceScroll.addView(choices, new ScrollView.LayoutParams(-1, -2));
            actions.addView(button(main, true), new LinearLayout.LayoutParams(-1, dp(48)));
            LinearLayout.LayoutParams choiceParams = new LinearLayout.LayoutParams(-1, -2);
            actions.addView(choiceScroll, choiceParams);
        }
        for (int i = 0; i < indices.size(); i++) {
            int index = indices.get(i);
            if (choices != null && index == main) continue;
            Button button = button(index, index == main);
            LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(stacked ? -1 : -2, dp(48));
            // Stacked 48 dp targets already leave 8 dp between the 40 dp pills.
            if (i > 0 && !stacked) params.setMarginStart(dp(8));
            (choices != null && index != cancel ? choices : actions).addView(button, params);
        }
        setContentView(card);
        getWindow().setLayout(width, ViewGroup.LayoutParams.WRAP_CONTENT);
        getWindow().setTitle(title);
    }

    private int findMain() {
        for (int i = 0; i < styles.length; i++) if (styles[i] == 0) return i;
        for (int i = 0; i < styles.length; i++) if (styles[i] == 2) return i;
        return 0;
    }

    private TextView text(String value, int size, int line, int color) {
        TextView text = new TextView(getContext());
        text.setText(value);
        text.setTextColor(color);
        text.setTextSize(size);
        text.setTypeface(Typeface.create("sans-serif", Typeface.NORMAL));
        text.setIncludeFontPadding(false);
        text.setMinHeight(Math.round(sp(line)));
        text.setLineSpacing(Math.max(0, sp(line) - text.getPaint().getFontMetricsInt(null)), 1);
        text.setTextDirection(View.TEXT_DIRECTION_LOCALE);
        text.setGravity(Gravity.START);
        return text;
    }

    private Button button(int index, boolean main) {
        int fill = palette[styles[index] == 2 ? 7 : main ? 3 : 5];
        int ink = palette[styles[index] == 2 ? 8 : main ? 4 : 6];
        GradientDrawable pill = shape(fill, 20);
        GradientDrawable mask = shape(Color.WHITE, 20);
        Button button = new Button(getContext(), null, 0) {
            private ValueAnimator motion;
            private float radius = 20;
            @Override public void setPressed(boolean pressed) {
                super.setPressed(pressed);
                if (motion != null) motion.cancel();
                motion = ValueAnimator.ofFloat(radius, pressed ? 8 : 20);
                motion.setDuration(120);
                motion.setInterpolator(new PathInterpolator(0.2f, 0, 0, 1));
                motion.addUpdateListener(value -> {
                    radius = (float) value.getAnimatedValue();
                    pill.setCornerRadius(dp(radius));
                    mask.setCornerRadius(dp(radius));
                });
                motion.start();
            }
        };
        button.setText(labels[index]);
        button.setContentDescription(labels[index]);
        button.setTextSize(14);
        button.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        button.setLineSpacing(Math.max(0, sp(20) - button.getPaint().getFontMetricsInt(null)), 1);
        button.setAllCaps(false);
        button.setSingleLine(true);
        button.setEllipsize(android.text.TextUtils.TruncateAt.END);
        button.setIncludeFontPadding(false);
        button.setMinHeight(0);
        button.setMinimumHeight(0);
        button.setMinWidth(dp(48));
        button.setMinimumWidth(dp(48));
        button.setGravity(Gravity.CENTER);
        button.setEnabled(enabled[index]);
        button.setTextColor(ink);
        InsetDrawable inset = new InsetDrawable(pill, 0, dp(4), 0, dp(4));
        RippleDrawable ripple = new RippleDrawable(ColorStateList.valueOf((ink & 0xFFFFFF) | 0x1F000000), inset, new InsetDrawable(mask, 0, dp(4), 0, dp(4)));
        button.setBackground(ripple);
        // After the background: an inset drawable replaces the view's padding with its own.
        button.setPadding(dp(24), 0, dp(24), 0);
        button.setStateListAnimator(null);
        if (!enabled[index]) button.setAlpha(0.38f);
        button.setOnClickListener(view -> {
            if (answered) return;
            answered = true;
            dismiss();
            listener.onDone(index, null);
        });
        return button;
    }

    private GradientDrawable shape(int color, float radius) {
        GradientDrawable result = new GradientDrawable();
        result.setColor(color);
        result.setCornerRadius(dp(radius));
        return result;
    }
    private int dp(float value) { return Math.round(value * activity.getResources().getDisplayMetrics().density); }
    private float sp(float value) { return android.util.TypedValue.applyDimension(android.util.TypedValue.COMPLEX_UNIT_SP, value, activity.getResources().getDisplayMetrics()); }
}
