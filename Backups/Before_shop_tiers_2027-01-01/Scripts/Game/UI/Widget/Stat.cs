using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>What a marked number is about: each has its own text colour (UiTheme ▸ Stats).</summary>
    public enum StatKind
    {
        /// <summary>Money coming in, and everything else that helps.</summary>
        Good,
        Speed,
        /// <summary>Seats, cargo room, wagons.</summary>
        Room,
        /// <summary>Materials and fees something takes.</summary>
        Cost,
        Bad,
        /// <summary>Time left, counts.</summary>
        Plain,
        Xp,
        /// <summary>Not a stat: the word in front of a plate ("Takes").</summary>
        Lead,
    }

    /// <summary>
    /// Marks the stats in a text for <see cref="StatPlates"/>, which colours them and puts one plate behind lines with stats
    /// that follow each other. One stat per line. Only for stats that help the player decide: when everything stands on a
    /// plate, nothing stands out. Not for tooltips and messages.
    /// </summary>
    public static class Stat
    {
        /// <summary>Room left and right of the stats inside their plate, in font sizes (4 pixels of the font).</summary>
        public const float Side = 0.5f;
        /// <summary>More room between the lines of a text with plates, in hundredths of a font size (1 pixel of the font).</summary>
        public const float LineRoom = 12.5f;

        /// <summary>Room over a text that starts with a plate, so it doesn't touch what is above (UI units).</summary>
        public const float TopRoom = 4f;

        private static readonly string Indent = $"<indent={Side.ToString(CultureInfo.InvariantCulture)}em>";
        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.CultureInvariant);
        private static readonly Regex Signed = new Regex(@"[+-]\$?\d[\d.,]*[A-Za-z]{0,2}(%|/min)?", RegexOptions.CultureInvariant);

        public static string Mark(StatKind kind, string what) =>
            string.IsNullOrEmpty(what) ? "" : $"<nobr><link={(int)kind}>{what}</link></nobr>";

        public static string Good(string what) => Mark(StatKind.Good, what);
        public static string Bad(string what) => Mark(StatKind.Bad, what);
        public static string Speed(string what) => Mark(StatKind.Speed, what);
        public static string Room(string what) => Mark(StatKind.Room, what);
        public static string Cost(string what) => Mark(StatKind.Cost, what);
        public static string Plain(string what) => Mark(StatKind.Plain, what);

        public static string Xp(string what) => Mark(StatKind.Xp, what);

        /// <summary>"3 Brass Gears" in the colour of that resource (ResourceDef ▸ Text Colour), its picture in front.</summary>
        public static string Of(ResourceDef resource, string what, StatKind otherwise = StatKind.Cost) =>
            resource == null || string.IsNullOrEmpty(what) ? Mark(otherwise, what)
                : !resource.HasTextColour ? Mark(otherwise, what).Insert("<nobr>".Length, Icon(resource).Length > 0 ? Icon(resource) : Icon(NoIcon))
                : $"<nobr>{Icon(resource)}<link={(int)otherwise}#{ColorUtility.ToHtmlStringRGB(resource.TextColour)}>{what}</link></nobr>";

        /// <summary>The sheet's empty cell, for a line without a picture under one with a picture.</summary>
        public const string NoIcon = "empty";

        /// <summary>
        /// A small picture for a text: "money" or a resource id (UiTheme ▸ Stat Icons, the default sprite asset of all texts).
        /// Nothing when the sheet has none of that name.
        /// </summary>
        public static string Icon(string name)
        {
            TMP_SpriteAsset icons = TMP_Settings.defaultSpriteAsset;
            return icons == null || string.IsNullOrEmpty(name) || icons.GetSpriteIndexFromName(name) < 0 ? "" : $"<sprite name=\"{name}\">";
        }

        public static string Icon(ResourceDef resource) => resource != null ? Icon(resource.Id) : "";

        private static readonly Regex Money = new Regex("(<sprite name=\"money\">)?(<nobr>)?((?:<link=[^>]*>)?[+-]?\\$)(?=\\d)", RegexOptions.CultureInvariant);

        /// <summary>Whether a banknote stands in front of money. Off since 2027-01-01: the $ says it already.</summary>
        public static readonly bool MoneyPicture = false;

        /// <summary>The banknote, or nothing while <see cref="MoneyPicture"/> is off.</summary>
        public static string Note => MoneyPicture ? Icon("money") : "";

        /// <summary>The <see cref="Note"/> in front of every amount of money. Texts set with <see cref="SetStats"/> and buttons get it by themselves.</summary>
        public static string Pictures(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('$') < 0) return text;
            string note = Note;
            return note.Length == 0 ? text : Money.Replace(text, m => m.Groups[1].Success ? m.Value : $"{m.Groups[2].Value}{note}{m.Groups[3].Value}");
        }

        /// <summary>The same for a text of one line (button, heading, plate): the picture may stand over its edges, so the letters stay where they are.</summary>
        /// <param name="faded">For a button that can't be pressed.</param>
        /// <param name="all">False when the text brings its pictures itself, where there is no room for one at every amount.</param>
        public static void SetPictured(this TMP_Text t, string text, bool faded = false, bool all = true)
        {
            text = (all ? Pictures(text) : text) ?? "";
            Vector4 room = t.margin;
            room.y = room.w = 0f;
            if (text.IndexOf("<sprite", System.StringComparison.Ordinal) >= 0 && t.font != null)
            {
                UnityEngine.TextCore.FaceInfo picture = TMP_Settings.defaultSpriteAsset.faceInfo, letters = t.font.faceInfo;
                float one = letters.scale / letters.pointSize;
                room.y = -Mathf.Max(0f, picture.ascentLine / picture.pointSize - letters.ascentLine * one) * t.fontSize;
                room.w = -Mathf.Max(0f, letters.descentLine * one - picture.descentLine / picture.pointSize) * t.fontSize;
                if (faded) text = text.Replace("\">", "\" color=#FFFFFF70>");
            }
            if (t.margin != room) t.margin = room;
            if (t.text != text) t.text = text;
        }

        /// <summary>A material without a picture leaves its place empty beside one with a picture, not when it stands alone. Without the <see cref="Note"/>, money and XP start at the edge.</summary>
        private static string Lined(string text)
        {
            if (text.IndexOf("<sprite", System.StringComparison.Ordinal) < 0) return text;
            string[] lines = text.Split('\n');
            string empty = Icon(NoIcon);
            for (int from = 0; from < lines.Length;)
            {
                int to = from;
                bool pictures = false;
                for (; to < lines.Length && OnPlate(lines[to]) && (to == from || lines[to].IndexOf(PlateStart) <= 0); to++) // a word in front starts another plate
                    pictures |= (Starts(lines[to], "<sprite") || Starts(lines[to], "<nobr><sprite")) && !Starts(lines[to], $"<nobr>{empty}");
                if (to == from) { from++; continue; }
                for (int i = from; empty.Length > 0 && i < to; i++)
                    if (!pictures) lines[i] = lines[i].Replace(empty, "");
                    else if (MoneyPicture && Starts(lines[i], "<nobr><link=")) lines[i] = lines[i].Insert(lines[i].IndexOf(PlateStart) + 1, empty);
                from = to;
            }
            return string.Join("\n", lines);
        }

        private static bool OnPlate(string line) => HasMarks(line) && !(line.IndexOf(PlateStart) < 0 && line.StartsWith(LeadStart, System.StringComparison.Ordinal));
        private static bool Starts(string line, string with) => string.CompareOrdinal(line, line.IndexOf(PlateStart) + 1, with, 0, with.Length) == 0;

        /// <summary>The same colour without a plate, for a name in a title or a sentence.</summary>
        public static string Tint(ResourceDef resource, string what) =>
            resource == null || !resource.HasTextColour || string.IsNullOrEmpty(what) ? what : $"<color=#{ColorUtility.ToHtmlStringRGB(resource.TextColour)}>{what}</color>";

        /// <summary>"+$120/min": what a line earns.</summary>
        public static string Income(BigNumber perMinute) =>
            Mark(perMinute.IsZero || perMinute.IsNegative ? StatKind.Plain : StatKind.Good, $"+${perMinute}/min");

        /// <summary>A whole short text by its sign: "+$35/min" is good, "-$35/min" bad, "same money" stays as it is.</summary>
        public static string Change(string text) =>
            string.IsNullOrEmpty(text) ? text : text[0] == '+' ? Good(text) : text[0] == '-' ? Bad(text) : text;

        /// <summary>Only the numbers with a sign inside a sentence: "+50%" in "+50% fares on long trips".</summary>
        public static string Amounts(string text) =>
            string.IsNullOrEmpty(text) ? text : Signed.Replace(text, m => Mark(m.Value[0] == '+' ? StatKind.Good : StatKind.Bad, m.Value));

        /// <summary>The same when more isn't better, or less is: "+10% Wear".</summary>
        public static string Amounts(string text, bool good) =>
            string.IsNullOrEmpty(text) ? text : Signed.Replace(text, m => Mark(good ? StatKind.Good : StatKind.Bad, m.Value));

        /// <summary>Of a longer stat only the number is marked, so the words can go on the next line.</summary>
        private const int LongestMark = 16;

        /// <summary>One line for each stat change: "+16% Seats", "-5% Speed".</summary>
        public static string Effects(IReadOnlyList<StatModifier> effects)
        {
            if (effects == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (StatModifier m in effects)
            {
                if (sb.Length > 0) sb.Append('\n');
                bool good = OccurrenceDef.IsGood(new BuildEffect { stat = m.stat, op = m.op, value = m.value });
                string what = TechTreeManager.DescribeEffects(new[] { m });
                sb.Append(what.Length > LongestMark ? Amounts(what, good) : Mark(!good ? StatKind.Bad : m.stat == StatType.PlayerXp ? StatKind.Xp : StatKind.Good, what));
            }
            return sb.ToString();
        }

        /// <summary>What a wagon does besides carrying: <see cref="UiFormat.WagonEffects"/> with marks.</summary>
        public static string Effects(WagonDef wagon, int level) => wagon == null ? "" :
            UiFormat.Lines(Named(wagon, Amounts(wagon.DescribeEffects(level))), Effects(wagon.Modifiers));

        /// <summary>The materials a wagon works with, and its XP, in their colours.</summary>
        private static string Named(WagonDef wagon, string text)
        {
            foreach (WagonEffect e in wagon.Effects)
            {
                if (e == null) continue;
                if (e.type == WagonEffectType.ManagerXp) text = Regex.Replace(text, $"<link={(int)StatKind.Good}>([^<]*)</link></nobr> XP", $"<link={(int)StatKind.Xp}>$1 XP</link></nobr>");
                foreach (ResourceDef r in new[] { e.input, e.output })
                    if (r != null) text = text.Replace(r.DisplayName, Tint(r, r.DisplayName));
            }
            return text;
        }

        /// <summary>One line for each part of "$500, 3 Brass Gears, 20 XP".</summary>
        public static string Gains(string list) => string.IsNullOrEmpty(list) ? "" : string.Join("\n", System.Array.ConvertAll(list.Split(new[] { ", " }, System.StringSplitOptions.None),
            part => part.Length > 0 && (part[0] == '+' || part[0] == '$' || char.IsDigit(part[0])) ? Good(part) : part));

        /// <summary>"2 Scrap Steel" "9 Brass Gears (have 4)": each in its colour, and what you have is red when it's short.</summary>
        /// <param name="names">False in a narrow column: a material that has a picture shows only that and the number.</param>
        public static string Materials(GameContext ctx, IReadOnlyList<ResourceAmount> list, bool names = true)
        {
            if (list == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (ResourceAmount m in list)
            {
                if (m.resource == null || m.amount <= 0) continue;
                if (sb.Length > 0) sb.Append('\n');
                long have = ctx?.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : m.amount;
                string what = UiFormat.Count(m.amount);
                if (names || Icon(m.resource).Length == 0) what += $" {m.resource.DisplayName}";
                sb.Append(Of(m.resource, what));
                if (have < m.amount) sb.Append(' ').Append(Bad($"(have {UiFormat.Count(have)})"));
            }
            return sb.ToString();
        }

        /// <summary>Stands where the plate begins, in every line that belongs to a word in front (see <see cref="After"/>).</summary>
        private const char PlateStart = '\uE000';
        private static readonly string LeadStart = $"<nobr><link={(int)StatKind.Lead}>";

        /// <summary>"Takes" in front, and the plate with the stats (one per line) after it instead of around it.</summary>
        public static string After(string word, string stats) =>
            string.IsNullOrEmpty(stats) ? "" : $"{Mark(StatKind.Lead, word)}{PlateStart}{stats.Replace("\n", $"\n{PlateStart}")}";

        /// <summary>The same for a narrow column: the plate starts on the line under the word.</summary>
        public static string Under(string word, string stats) => string.IsNullOrEmpty(stats) ? "" : $"{Mark(StatKind.Lead, word)}\n{stats}";

        /// <summary>
        /// What a contract pays, for the right end of its row: money and XP in one column, materials (picture and number) in
        /// the next, so it is never higher than two lines. Up to two rewards stand under each other.
        /// </summary>
        /// <param name="width">Room it takes, in font sizes.</param>
        public static string RewardsBeside(QuestDef quest, string word, TMP_FontAsset font, out float width)
        {
            List<string> first = new List<string>(), second = new List<string>();
            if (quest.RewardMoney > 0d) first.Add(Good($"${new BigNumber(quest.RewardMoney)}"));
            if (quest.RewardResources != null)
                foreach (ResourceAmount r in quest.RewardResources)
                    if (r.resource != null && r.amount > 0L)
                        second.Add(Of(r.resource, Icon(r.resource).Length > 0 ? UiFormat.Count(r.amount) : $"{UiFormat.Count(r.amount)} {r.resource.DisplayName}", StatKind.Good));
            bool few = first.Count + second.Count + (quest.RewardXp > 0 ? 1 : 0) <= 2;
            if (few) { first.AddRange(second); second.Clear(); }
            if (quest.RewardXp > 0) first.Add(Xp($"{quest.RewardXp} XP"));
            if (second.Count > first.Count) (first, second) = (second, first); // the plate starts where the first column does
            if (first.Count == 0) { width = 0f; return ""; }

            bool lead = !string.IsNullOrEmpty(word);
            float plate = lead ? Width(font, word) + 1.5f * Side : Side, next = 0f, end = 0f; // as Indented puts it
            foreach (string s in first) next = Mathf.Max(next, plate + WidthOf(font, s));
            foreach (string s in second) end = Mathf.Max(end, WidthOf(font, s));
            width = (second.Count > 0 ? next + ColumnGap + end : next) + Side;
            for (int i = 0; i < second.Count; i++)
                first[i] += $"<pos={(next + ColumnGap).ToString("0.###", CultureInfo.InvariantCulture)}em>{second[i]}";
            string stats = string.Join("\n", first);
            return lead ? After(word, stats) : stats;
        }

        /// <summary>Between two columns on one plate, in font sizes.</summary>
        private const float ColumnGap = 0.75f;

        /// <summary>Width of a stat with its picture, in font sizes.</summary>
        private static float WidthOf(TMP_FontAsset font, string stat)
        {
            float w = Width(font, Tags.Replace(stat, ""));
            TMP_SpriteAsset icons = TMP_Settings.defaultSpriteAsset;
            if (icons != null && icons.spriteGlyphTable.Count > 0 && stat.Contains("<sprite"))
                w += icons.spriteGlyphTable[0].metrics.horizontalAdvance / icons.faceInfo.pointSize;
            return w;
        }

        /// <summary>Width of a word in font sizes.</summary>
        private static float Width(TMP_FontAsset font, string word)
        {
            float w = 0f;
            foreach (char c in word)
                if (font.characterLookupTable.TryGetValue(c, out TMP_Character l)) w += l.glyph.metrics.horizontalAdvance * l.glyph.scale * l.scale;
            return w / font.faceInfo.pointSize * font.faceInfo.scale;
        }

        public static bool HasMarks(string text) => text != null && text.Contains("<link=");

        /// <summary>Lines with stats start a little to the right, so the edge of their plate is where the other lines start.</summary>
        private static string Indented(string text, TMP_FontAsset font)
        {
            string[] lines = text.Split('\n');
            string from = "";
            for (int i = 0; i < lines.Length; i++)
            {
                if (!HasMarks(lines[i])) continue;
                int plate = lines[i].IndexOf(PlateStart);
                if (plate < 0 && lines[i].StartsWith(LeadStart, System.StringComparison.Ordinal)) continue; // a word over its plate
                if (plate < 0) { lines[i] = $"{Indent}{lines[i]}</indent>"; continue; }
                string word = lines[i].Substring(0, plate);
                // The word, a gap, and the plate's own edge.
                if (plate > 0) from = $"<indent={(Width(font, Tags.Replace(word, "")) + 1.5f * Side).ToString("0.###", CultureInfo.InvariantCulture)}em>";
                lines[i] = $"{word}{from}{lines[i].Substring(plate + 1)}</indent>";
            }
            return string.Join("\n", lines);
        }

        /// <summary>Sets a text that may have marks: with a plate its lines stand a little further apart.</summary>
        /// <param name="pictures">Puts the banknote in front of money, while there is one. False where a picture stands beside the text already.</param>
        public static void SetStats(this TMP_Text t, string text, bool roomOnTop = true, bool pictures = true)
        {
            if (pictures) text = Pictures(text);
            if (text != null && t.horizontalAlignment == HorizontalAlignmentOptions.Left) text = Lined(text);
            float room = HasMarks(text) ? LineRoom : 0f;
            if (!Mathf.Approximately(t.lineSpacing, room)) t.lineSpacing = room;
            int first = room > 0f && roomOnTop ? text.IndexOf("<link=", System.StringComparison.Ordinal) : -1, line = first >= 0 ? text.IndexOf('\n') : -1;
            float top = first >= 0 && (line < 0 || first < line) ? TopRoom : 0f;
            if (!Mathf.Approximately(t.margin.y, top)) t.margin = new Vector4(t.margin.x, top, t.margin.z, t.margin.w);
            t.text = room > 0f && t.horizontalAlignment == HorizontalAlignmentOptions.Left ? Indented(text, t.font) : text?.Replace(PlateStart, ' ') ?? "";
        }
    }
}
