package com.riseon.platform;

import android.content.Context;
import android.os.Build;

/** Role order matches PlatformColors. Defaults are supplied by its single C# table. */
final class MaterialColors {
    private MaterialColors() { }

    static int[] read(Context context, int[] light, int[] dark) {
        boolean night = PlatformBridge.isDark(context);
        int[] result = (night ? dark : light).clone();
        if (Build.VERSION.SDK_INT >= 34) {
            int[] ids = night ? new int[] {
                android.R.color.system_surface_container_high_dark, android.R.color.system_on_surface_dark,
                android.R.color.system_on_surface_variant_dark, android.R.color.system_primary_dark,
                android.R.color.system_on_primary_dark, android.R.color.system_secondary_container_dark,
                android.R.color.system_on_secondary_container_dark, android.R.color.system_error_dark,
                android.R.color.system_on_error_dark, android.R.color.system_outline_variant_dark,
                android.R.color.system_neutral1_1000
            } : new int[] {
                android.R.color.system_surface_container_high_light, android.R.color.system_on_surface_light,
                android.R.color.system_on_surface_variant_light, android.R.color.system_primary_light,
                android.R.color.system_on_primary_light, android.R.color.system_secondary_container_light,
                android.R.color.system_on_secondary_container_light, android.R.color.system_error_light,
                android.R.color.system_on_error_light, android.R.color.system_outline_variant_light,
                android.R.color.system_neutral1_1000
            };
            for (int i = 0; i < ids.length; i++) result[i] = context.getColor(ids[i]);
        } else if (Build.VERSION.SDK_INT >= 31) {
            int neutral = context.getColor(android.R.color.system_neutral2_600);
            CamColor cam = CamColor.fromColor(neutral);
            result[0] = CamColor.toColor(cam.getHue(), cam.getChroma(), night ? 17 : 92);
            int[] ids = night ? new int[] {
                android.R.color.system_neutral2_100, android.R.color.system_neutral2_200,
                android.R.color.system_accent1_200, android.R.color.system_accent1_800,
                android.R.color.system_accent2_700, android.R.color.system_accent2_100
            } : new int[] {
                android.R.color.system_neutral2_900, android.R.color.system_neutral2_700,
                android.R.color.system_accent1_600, android.R.color.system_accent1_0,
                android.R.color.system_accent2_100, android.R.color.system_accent2_900
            };
            for (int i = 0; i < ids.length; i++) result[i + 1] = context.getColor(ids[i]);
            result[9] = context.getColor(night ? android.R.color.system_neutral2_700 : android.R.color.system_neutral2_200);
            result[10] = context.getColor(android.R.color.system_neutral2_1000);
        }
        return result;
    }
}
