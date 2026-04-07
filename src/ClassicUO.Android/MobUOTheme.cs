// SPDX-License-Identifier: BSD-2-Clause

using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace ClassicUO.Android
{
    /// <summary>
    /// Dark parchment color palette and UI factory helpers for the Android MobUO screens.
    /// Mirrors <c>ClassicUO.iOS.MobUOTheme</c>.
    /// </summary>
    internal static class MobUOTheme
    {
        // Palette (matches iOS MobUOTheme exactly)
        public static readonly Color Background    = Color.Rgb(0x1C, 0x14, 0x08);
        public static readonly Color CardBg        = Color.Rgb(0x2E, 0x1F, 0x0A);
        public static readonly Color Accent        = Color.Rgb(0xC8, 0x86, 0x0A);
        public static readonly Color TextPrimary   = Color.Rgb(0xF0, 0xD0, 0x80);
        public static readonly Color TextSecondary = Color.Rgb(0xA0, 0x80, 0x40);
        public static readonly Color Danger        = Color.Rgb(0xAA, 0x33, 0x00);
        public static readonly Color FieldBg       = Color.Rgb(0x3A, 0x28, 0x10);

        // ------------------------------------------------------------------
        // Factory helpers
        // ------------------------------------------------------------------

        public static TextView MakeLabel(Context ctx, string text)
        {
            var tv = new TextView(ctx);
            tv.Text      = text;
            tv.SetTextColor(TextPrimary);
            tv.TextSize  = 16f;
            return tv;
        }

        public static TextView MakeSectionHeader(Context ctx, string text)
        {
            var tv = new TextView(ctx);
            tv.Text      = text.ToUpperInvariant();
            tv.SetTextColor(TextSecondary);
            tv.TextSize  = 11f;
            tv.SetTypeface(null, global::Android.Graphics.TypefaceStyle.Bold);
            return tv;
        }

        public static EditText MakeEditText(Context ctx, string hint, string text)
        {
            var et = new EditText(ctx);
            et.Hint = hint;
            et.Text = text;
            et.SetTextColor(TextPrimary);
            et.SetHintTextColor(TextSecondary);
            et.SetBackgroundColor(FieldBg);
            et.Background?.SetColorFilter(
                new BlendModeColorFilter(Accent, BlendMode.SrcAtop!));
            et.SetPadding(24, 12, 24, 12);
            return et;
        }

        public static Button MakePrimaryButton(Context ctx, string title)
        {
            var btn = new Button(ctx);
            btn.Text = title;
            btn.SetTextColor(Background);
            btn.SetBackgroundColor(Accent);
            ApplyRoundedCorners(btn, 16f);
            return btn;
        }

        public static Button MakeSecondaryButton(Context ctx, string title)
        {
            var btn = new Button(ctx);
            btn.Text = title;
            btn.SetTextColor(Accent);
            btn.SetBackgroundColor(Color.Transparent);
            var border = new GradientDrawable();
            border.SetStroke(3, Accent);
            border.SetCornerRadius(16f);
            btn.Background = border;
            return btn;
        }

        public static Button MakeDangerButton(Context ctx, string title)
        {
            var btn = new Button(ctx);
            btn.Text = title;
            btn.SetTextColor(Color.White);
            btn.SetBackgroundColor(Danger);
            ApplyRoundedCorners(btn, 16f);
            return btn;
        }

        public static LinearLayout MakeCardView(Context ctx)
        {
            var card = new LinearLayout(ctx);
            card.Orientation = Orientation.Vertical;
            card.SetBackgroundColor(CardBg);
            int pad = DpToPx(ctx, 16);
            card.SetPadding(pad, pad, pad, pad);
            var border = new GradientDrawable();
            border.SetColor(CardBg);
            border.SetStroke(DpToPx(ctx, 1), Accent);
            border.SetCornerRadius(DpToPx(ctx, 12));
            card.Background = border;
            return card;
        }

        public static int DpToPx(Context ctx, float dp) =>
            (int)(dp * ctx.Resources!.DisplayMetrics!.Density + 0.5f);

        private static void ApplyRoundedCorners(View view, float radius)
        {
            var shape = new GradientDrawable();
            shape.SetColor((view as Button)?.CurrentTextColor ?? Accent);
            // Background colour already set; just set corner radius via layer
            var existing = view.Background;
            if (existing is GradientDrawable gd)
            {
                gd.SetCornerRadius(radius);
            }
        }
    }
}
