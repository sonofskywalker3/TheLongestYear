using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.UI
{
    /// <summary>A villager's face among a card's goal icons, its count the heart level to reach. Only ever
    /// drawn: it is never given, saved or put in a list the game keeps.</summary>
    internal sealed class HeartGoalIcon : Object
    {
        private const float Frame = 64f;
        private const int HeartScale = 2;
        private static readonly Rectangle Heart = new(211, 428, 7, 6);
        private readonly NPC _who;

        private HeartGoalIcon(NPC who, int hearts) : base("0", hearts) => _who = who;

        public override string DisplayName => WeekGoalText.Hearts(_who.displayName, Stack);

        public override void drawInMenu(SpriteBatch b, Vector2 location, float scaleSize, float transparency, float layerDepth,
            StackDrawType drawStackNumber, Color color, bool drawShadow)
        {
            Rectangle face = _who.getMugShotSourceRect();
            // As wide as an item's sprite, sitting on the same line.
            float scale = 16f * 4f * scaleSize / face.Width;
            Vector2 middle = location + new Vector2(Frame / 2f);
            b.Draw(_who.Sprite.Texture, middle, face, color * transparency, 0f,
                new Vector2(face.Width / 2f, face.Height / 2f), scale * 0.85f, SpriteEffects.None, layerDepth);
            b.Draw(Game1.mouseCursors, middle + new Vector2(face.Width * scale / 2f - Heart.Width * HeartScale, face.Height * scale / 2f - Heart.Height * HeartScale * 2),
                Heart, Color.White * transparency, 0f, Vector2.Zero, HeartScale, SpriteEffects.None, layerDepth + 0.001f);
        }

        /// <summary>The icon for any Year 2 goal, or null when its villager is gone.</summary>
        internal static Item For(WeekGoal goal)
        {
            if (goal.Kind == WeekGoalKind.Hearts)
                return Game1.getCharacterFromName(goal.Subject) is { } who ? new HeartGoalIcon(who, goal.Due) : null;
            return ItemRegistry.Create(goal.Kind == WeekGoalKind.Walnuts ? WeekGoalText.WalnutId : goal.ItemId, goal.Due);
        }
    }

    /// <summary>A Year 2 goal in words, for the quest and the hover.</summary>
    internal static class WeekGoalText
    {
        internal const string WalnutId = "(O)73";

        internal static string Hearts(string who, int hearts)
            => Strings.Get("year2.goal.hearts", new Dictionary<string, string> { ["count"] = hearts.ToString(), ["who"] = who });

        internal static string Of(WeekGoal goal, int walnutsFound) => goal.Kind switch
        {
            WeekGoalKind.Hearts => Hearts(Game1.getCharacterFromName(goal.Subject)?.displayName ?? goal.Subject, goal.Due),
            WeekGoalKind.Walnuts => Strings.Get("year2.goal.walnuts", new Dictionary<string, string>
                { ["held"] = System.Math.Clamp(walnutsFound - goal.From, 0, goal.Due).ToString(), ["due"] = goal.Due.ToString() }),
            _ => Strings.Get("year2.goal.supply", new Dictionary<string, string>
                { ["count"] = goal.Due.ToString(), ["item"] = ItemRegistry.GetDataOrErrorItem(goal.ItemId).DisplayName }),
        };
    }
}
