using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.UI
{
    /// <summary>
    /// Year 2: the log lists parrot jobs in place of the Community Center's bundles. A job is here once its
    /// parrot was hired this loop, which is when the player learns what it asks for (Jeff, 2026-12-23), and
    /// goes when it is built.
    /// </summary>
    internal sealed partial class SeasonGoalsMenu
    {
        private const int JobIconStride = 140, JobCountGap = 8;
        private static readonly Color StillNeeded = new(160, 34, 34);

        private bool IsJobLog => _meta?.Year2Started == true;

        private void BuildJobEntries()
            => _entries.AddRange(ParrotKeeps.All.Select(k => k.Job)
                .Where(job => ParrotJobs.IsHired(_run, job))
                .OrderBy(job => ParrotJobs.IsFilled(_run, job))   // the finished ones last
                .Select(job => BundleEntry.ForJob(job, JobName(job), JobPlace(job), ParrotJobs.Asked(_run, job),
                    ParrotJobs.Given(_run, job))));

        private static int IconStride(BundleEntry e) => e.Job != null ? JobIconStride : IngredientIconSize + IngredientIconGap;

        private static string JobName(string job) => job switch
        {
            "Turtle" => Strings.Get("year2.job.turtle"),
            "Bridge" => Strings.Get("year2.job.bridge"),
            "Trader" => Strings.Get("year2.job.trader"),
            "Resort" => Strings.Get("year2.job.resort"),
            "House" => Strings.Get("year2.job.house"),
            "House_Mailbox" => Strings.Get("year2.job.mailbox"),
            "Obelisk" => Strings.Get("year2.job.obelisk"),
            "ParrotPlatforms" => Strings.Get("year2.job.platforms"),
            "VolcanoBridge" => Strings.Get("year2.job.volcano-bridge"),
            _ => Strings.Get("year2.job.volcano-exit"),
        };

        private static string JobPlace(string job) => job switch
        {
            "Turtle" or "Resort" => Strings.Get("year2.job.at.south"),
            "Bridge" or "Trader" => Strings.Get("year2.job.at.north"),
            "House" or "House_Mailbox" or "Obelisk" or "ParrotPlatforms" => Strings.Get("year2.job.at.west"),
            _ => Strings.Get("year2.job.at.volcano"),
        };

        private static string JobHeadline(BundleEntry e)
            => Strings.Get("year2.job.headline", new Dictionary<string, string> { ["title"] = e.Title, ["place"] = e.ThemeTag });

        private static string JobBadge(BundleEntry e)
            => Strings.Get("year2.job.brought", new Dictionary<string, string> { ["have"] = e.Have.ToString(), ["need"] = e.Need.ToString() });

        private bool IsGiven(BundleEntry e, int k) => ParrotJobs.IsGiven(_run, e.Job, e.Supplies[k]);

        private string JobItemText(BundleEntry e, int k)
            => $"{ItemRegistry.GetDataOrErrorItem(e.MissingItems[k]).DisplayName} x{e.Supplies[k].Count}"
                + (IsGiven(e, k) ? "\n" + Strings.Get("year2.job.given") : "")
                + (IsJobGoal(e, k) ? "\n" + Strings.Get("menu.goals.week-goal") : "");

        /// <summary>One of this week's goals, and still wanted.</summary>
        private bool IsJobGoal(BundleEntry e, int k)
            => !IsGiven(e, k) && _run.YearTwoGoals.Any(g => g.Kind == WeekGoalKind.Supply && g.Subject == e.Job && g.ItemId == e.MissingItems[k]);

        private void DrawJobIcons(SpriteBatch b, Rectangle row, BundleEntry e)
        {
            for (int k = 0; k < ShownIcons(e, row); k++)
            {
                Rectangle at = IconRect(row, k, IconStride(e));
                ResolveItem(e.MissingItems[k])?.drawInMenu(b, new Vector2(at.X, at.Y), 1f, 1f, 0.86f, StackDrawType.Hide, Color.White, drawShadow: true);
                if (IsJobGoal(e, k))
                    b.Draw(Game1.mouseCursors, new Vector2(at.Right - WeekMarkSource.Width * WeekMarkScale, at.Y - WeekMarkLift),
                        WeekMarkSource, Color.White, 0f, Vector2.Zero, WeekMarkScale, SpriteEffects.None, 0.9f);
                Utility.drawTextWithShadow(b, e.Supplies[k].Count.ToString(), Game1.smallFont,
                    new Vector2(at.Right + JobCountGap, at.Center.Y - Game1.smallFont.LineSpacing / 2f), IsGiven(e, k) ? Color.DarkGreen : Game1.textColor);
            }
        }

        private void DrawNoJobs(SpriteBatch b)
        {
            if (!IsJobLog || _entries.Count > 0) return;
            string text = Strings.Get("year2.job.none");
            Vector2 size = Game1.smallFont.MeasureString(text);
            Utility.drawTextWithShadow(b, text, Game1.smallFont,
                new Vector2(xPositionOnScreen + (width - size.X) / 2f, yPositionOnScreen + (height - size.Y) / 2f), Game1.textColor);
        }
    }
}
