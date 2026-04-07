// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using ClassicUO.Mobile;
using UIKit;

namespace ClassicUO.iOS
{
    /// <summary>
    /// MobUO launcher screen — shows a scrollable list of server configuration cards.
    /// Each card has Launch and Edit buttons.
    /// </summary>
    internal sealed class LauncherViewController : UIViewController
    {
        /// <summary>Called when the user taps Launch on a configuration.</summary>
        public Action<ServerConfiguration>? LaunchAction { get; set; }

        private UIStackView? _stack;
        private UIScrollView? _scroll;

        // ------------------------------------------------------------------
        // View lifecycle
        // ------------------------------------------------------------------

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            Title = "MobUO";
            View!.BackgroundColor = MobUOTheme.Background;

            // Right bar button: "+ New"
            NavigationItem.RightBarButtonItem = new UIBarButtonItem(
                UIBarButtonSystemItem.Add,
                (_, _) => PushConfigVC(null));

            _scroll = new UIScrollView { TranslatesAutoresizingMaskIntoConstraints = false };
            View.AddSubview(_scroll);

            _stack = new UIStackView
            {
                Axis         = UILayoutConstraintAxis.Vertical,
                Spacing      = 16,
                Distribution = UIStackViewDistribution.Fill,
                Alignment    = UIStackViewAlignment.Fill,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            _scroll.AddSubview(_stack);

            var g  = View.SafeAreaLayoutGuide;
            var cg = _scroll.ContentLayoutGuide;
            var fg = _scroll.FrameLayoutGuide;

            NSLayoutConstraint.ActivateConstraints(new[]
            {
                _scroll.TopAnchor.ConstraintEqualTo(g.TopAnchor),
                _scroll.LeadingAnchor.ConstraintEqualTo(g.LeadingAnchor),
                _scroll.TrailingAnchor.ConstraintEqualTo(g.TrailingAnchor),
                _scroll.BottomAnchor.ConstraintEqualTo(g.BottomAnchor),

                _stack.TopAnchor.ConstraintEqualTo(cg.TopAnchor, 20),
                _stack.LeadingAnchor.ConstraintEqualTo(cg.LeadingAnchor, 20),
                _stack.TrailingAnchor.ConstraintEqualTo(cg.TrailingAnchor, -20),
                _stack.BottomAnchor.ConstraintEqualTo(cg.BottomAnchor, -20),
                _stack.WidthAnchor.ConstraintEqualTo(fg.WidthAnchor, 1, -40),
            });
        }

        public override void ViewWillAppear(bool animated)
        {
            base.ViewWillAppear(animated);
            ReloadCards();
        }

        // ------------------------------------------------------------------
        // Card list
        // ------------------------------------------------------------------

        private void ReloadCards()
        {
            // Remove existing cards
            foreach (var sub in _stack!.ArrangedSubviews)
                _stack.RemoveArrangedSubview(sub);

            var configs = ServerConfiguration.LoadAll();

            if (configs.Count == 0)
            {
                _stack.AddArrangedSubview(MakeEmptyCard());
            }
            else
            {
                foreach (var config in configs)
                    _stack.AddArrangedSubview(MakeConfigCard(config));
            }

            // "+ New Configuration" button at bottom
            var newBtn = MobUOTheme.MakeSecondaryButton("+ New Configuration");
            newBtn.TouchUpInside += (_, _) => PushConfigVC(null);
            newBtn.HeightAnchor.ConstraintEqualTo(48).Active = true;
            _stack.AddArrangedSubview(newBtn);
        }

        private UIView MakeEmptyCard()
        {
            var card = MobUOTheme.MakeCardView();

            var label = MobUOTheme.MakeLabel(
                "No servers configured.\nTap + to add your first server.",
                UIFont.SystemFontOfSize(16),
                MobUOTheme.TextSecondary,
                UITextAlignment.Center);
            card.AddSubview(label);

            NSLayoutConstraint.ActivateConstraints(new[]
            {
                label.TopAnchor.ConstraintEqualTo(card.TopAnchor, 32),
                label.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, 20),
                label.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -20),
                label.BottomAnchor.ConstraintEqualTo(card.BottomAnchor, -32),
            });

            return card;
        }

        private UIView MakeConfigCard(ServerConfiguration config)
        {
            var card = MobUOTheme.MakeCardView();

            var nameLabel = MobUOTheme.MakeLabel(
                config.Name,
                UIFont.BoldSystemFontOfSize(18),
                MobUOTheme.TextPrimary);

            string encText = config.Encryption == 0 ? "No enc" : "Auto enc";
            var serverLabel = MobUOTheme.MakeLabel(
                $"{config.ServerIP}:{config.Port}  ·  {encText}",
                UIFont.SystemFontOfSize(14),
                MobUOTheme.TextSecondary);

            var dataLabel = MobUOTheme.MakeLabel(
                config.HasData ? "UO data: ready" : "UO data: not downloaded",
                UIFont.SystemFontOfSize(13),
                config.HasData ? MobUOTheme.Accent : MobUOTheme.Danger);

            var launchBtn = MobUOTheme.MakePrimaryButton("Launch");
            launchBtn.HeightAnchor.ConstraintEqualTo(40).Active = true;
            launchBtn.TouchUpInside += (_, _) => LaunchConfig(config);

            var editBtn = MobUOTheme.MakeSecondaryButton("Edit");
            editBtn.HeightAnchor.ConstraintEqualTo(40).Active = true;
            editBtn.TouchUpInside += (_, _) => PushConfigVC(config);

            var btnRow = new UIStackView(new UIView[] { launchBtn, editBtn })
            {
                Axis         = UILayoutConstraintAxis.Horizontal,
                Spacing      = 12,
                Distribution = UIStackViewDistribution.FillEqually,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };

            card.AddSubview(nameLabel);
            card.AddSubview(serverLabel);
            card.AddSubview(dataLabel);
            card.AddSubview(btnRow);

            const float m = 16f, g = 8f;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                nameLabel.TopAnchor.ConstraintEqualTo(card.TopAnchor, m),
                nameLabel.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, m),
                nameLabel.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -m),

                serverLabel.TopAnchor.ConstraintEqualTo(nameLabel.BottomAnchor, g),
                serverLabel.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, m),
                serverLabel.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -m),

                dataLabel.TopAnchor.ConstraintEqualTo(serverLabel.BottomAnchor, 4),
                dataLabel.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, m),
                dataLabel.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -m),

                btnRow.TopAnchor.ConstraintEqualTo(dataLabel.BottomAnchor, m),
                btnRow.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, m),
                btnRow.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -m),
                btnRow.BottomAnchor.ConstraintEqualTo(card.BottomAnchor, -m),
            });

            return card;
        }

        // ------------------------------------------------------------------
        // Navigation
        // ------------------------------------------------------------------

        private void PushConfigVC(ServerConfiguration? config)
        {
            var vc = new ConfigurationViewController(config)
            {
                LaunchAction = LaunchAction,
            };
            NavigationController?.PushViewController(vc, true);
        }

        private void LaunchConfig(ServerConfiguration config)
        {
            if (!config.HasData)
            {
                var vc = new ConfigurationViewController(config)
                {
                    LaunchAction = LaunchAction,
                };
                NavigationController?.PushViewController(vc, true);
                return;
            }

            LaunchAction?.Invoke(config);
        }
    }
}
