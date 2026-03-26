// SPDX-License-Identifier: BSD-2-Clause

using CoreGraphics;
using Foundation;
using UIKit;

namespace ClassicUO.iOS
{
    /// <summary>
    /// Dark parchment color palette and UI factory helpers shared across all MobUO screens.
    /// </summary>
    internal static class MobUOTheme
    {
        // Palette
        public static readonly UIColor Background    = UIColor.FromRGB(0x1C, 0x14, 0x08);
        public static readonly UIColor CardBg        = UIColor.FromRGB(0x2E, 0x1F, 0x0A);
        public static readonly UIColor Accent        = UIColor.FromRGB(0xC8, 0x86, 0x0A);
        public static readonly UIColor TextPrimary   = UIColor.FromRGB(0xF0, 0xD0, 0x80);
        public static readonly UIColor TextSecondary = UIColor.FromRGB(0xA0, 0x80, 0x40);
        public static readonly UIColor Danger        = UIColor.FromRGB(0xAA, 0x33, 0x00);
        public static readonly UIColor FieldBg       = UIColor.FromRGB(0x3A, 0x28, 0x10);

        // ------------------------------------------------------------------
        // Factory helpers
        // ------------------------------------------------------------------

        public static UILabel MakeLabel(
            string text,
            UIFont font,
            UIColor color,
            UITextAlignment align = UITextAlignment.Left) =>
            new UILabel
            {
                Text          = text,
                Font          = font,
                TextColor     = color,
                TextAlignment = align,
                Lines         = 0,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };

        public static UILabel MakeSectionHeader(string text) =>
            MakeLabel(
                text.ToUpperInvariant(),
                UIFont.SystemFontOfSize(11, UIFontWeight.Semibold),
                TextSecondary);

        public static UITextField MakeTextField(
            string placeholder,
            string text,
            UIKeyboardType keyboard = UIKeyboardType.Default)
        {
            var tf = new UITextField
            {
                Placeholder            = placeholder,
                Text                   = text,
                KeyboardType           = keyboard,
                AutocorrectionType     = UITextAutocorrectionType.No,
                AutocapitalizationType = UITextAutocapitalizationType.None,
                ClearButtonMode        = UITextFieldViewMode.WhileEditing,
                BackgroundColor        = FieldBg,
                TextColor              = TextPrimary,
                TintColor              = Accent,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            tf.AttributedPlaceholder = new NSAttributedString(
                placeholder,
                new UIStringAttributes { ForegroundColor = TextSecondary });
            tf.Layer.CornerRadius = 8;
            tf.Layer.BorderWidth  = 1;
            tf.Layer.BorderColor  = Accent.CGColor;
            // Left padding
            tf.LeftView     = new UIView(new CGRect(0, 0, 10, 1));
            tf.LeftViewMode = UITextFieldViewMode.Always;
            return tf;
        }

        public static UIView MakeCardView()
        {
            var card = new UIView
            {
                BackgroundColor = CardBg,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            card.Layer.CornerRadius = 12;
            card.Layer.BorderWidth  = 1;
            card.Layer.BorderColor  = Accent.CGColor;
            return card;
        }

        public static UIButton MakePrimaryButton(string title)
        {
            var btn = UIButton.FromType(UIButtonType.System);
            btn.SetTitle(title, UIControlState.Normal);
            btn.SetTitleColor(Background, UIControlState.Normal);
            btn.BackgroundColor    = Accent;
            btn.Layer.CornerRadius = 8;
            btn.TranslatesAutoresizingMaskIntoConstraints = false;
            return btn;
        }

        public static UIButton MakeSecondaryButton(string title)
        {
            var btn = UIButton.FromType(UIButtonType.System);
            btn.SetTitle(title, UIControlState.Normal);
            btn.SetTitleColor(Accent, UIControlState.Normal);
            btn.BackgroundColor    = UIColor.Clear;
            btn.Layer.CornerRadius = 8;
            btn.Layer.BorderWidth  = 1;
            btn.Layer.BorderColor  = Accent.CGColor;
            btn.TranslatesAutoresizingMaskIntoConstraints = false;
            return btn;
        }

        public static UIButton MakeDangerButton(string title)
        {
            var btn = UIButton.FromType(UIButtonType.System);
            btn.SetTitle(title, UIControlState.Normal);
            btn.SetTitleColor(UIColor.White, UIControlState.Normal);
            btn.BackgroundColor    = Danger;
            btn.Layer.CornerRadius = 8;
            btn.TranslatesAutoresizingMaskIntoConstraints = false;
            return btn;
        }

        public static void StyleNavigationController(UINavigationController nav)
        {
            var appearance = new UINavigationBarAppearance();
            appearance.ConfigureWithOpaqueBackground();
            appearance.BackgroundColor       = Background;
            appearance.TitleTextAttributes   = new UIStringAttributes { ForegroundColor = Accent };
            appearance.ShadowColor           = Accent;
            nav.NavigationBar.StandardAppearance   = appearance;
            nav.NavigationBar.ScrollEdgeAppearance = appearance;
            nav.NavigationBar.TintColor            = Accent;
        }
    }
}
