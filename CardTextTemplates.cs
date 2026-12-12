using System;
using System.Collections.Generic;
using DiskCardGame;

namespace SimplifiedChineseLanguagePack
{
    // Some callers insert the name before asking Localization to translate.
    // Keep the finite vocabulary and the surrounding phrases separately. A
    // card pool of N entries and M phrases then takes N + M records.
    internal sealed class CardTextTemplates
    {
        private const string Slot = "{name}";
        private const string Description = "{description}";
        private readonly Dictionary<(string Name, string Description), (string Name, string Description)> names = new();
        private readonly Dictionary<char, List<Pattern>> byFirst = new();
        private readonly Dictionary<char, List<Pattern>> byLast = new();
        private int minLength = int.MaxValue;

        private sealed class Pattern
        {
            internal string Prefix, Suffix, BeforeName, AfterName;
            internal bool HasDescription;
        }

        internal void AddName(string source, string localized)
        {
            names[(Localization.FormatString(source ?? string.Empty), null)] = (localized ?? string.Empty, null);
        }

        // A description belongs to the card that supplied it. Keep the pair
        // intact even when two cards have the same display name.
        internal void AddDescription(string source, string localized, string description, string translatedDescription)
        {
            names[(Localization.FormatString(source ?? string.Empty), Localization.FormatString(description ?? string.Empty))]
                = (localized ?? string.Empty, translatedDescription ?? string.Empty);
        }

        internal void Add(string source, string localized)
        {
            bool hasDescription = source.EndsWith(Description, StringComparison.Ordinal);
            if (hasDescription)
            {
                if (!localized.EndsWith(Description, StringComparison.Ordinal)) throw new ArgumentException("Missing description in " + source);
                source = source.Substring(0, source.Length - Description.Length);
                localized = localized.Substring(0, localized.Length - Description.Length);
            }
            int input = source.IndexOf(Slot, StringComparison.Ordinal);
            int output = localized.IndexOf(Slot, StringComparison.Ordinal);
            if (input < 0 || output < 0) throw new ArgumentException("Missing name slot in " + source);
            var pattern = new Pattern
            {
                HasDescription = hasDescription,
                Prefix = Localization.FormatString(source.Substring(0, input)),
                Suffix = Localization.FormatString(source.Substring(input + Slot.Length)),
                BeforeName = localized.Substring(0, output),
                AfterName = localized.Substring(output + Slot.Length)
            };
            bool startsWithName = pattern.Prefix.Length == 0;
            if (hasDescription && (startsWithName || pattern.Suffix.Length == 0))
                throw new ArgumentException("Expected a prefix and a separator before the description in " + source);
            if (startsWithName && pattern.Suffix.Length == 0)
                throw new ArgumentException("Missing fixed text in " + source);
            minLength = Math.Min(minLength, pattern.Prefix.Length + pattern.Suffix.Length);
            var index = startsWithName ? byLast : byFirst;
            char key = startsWithName ? pattern.Suffix[pattern.Suffix.Length - 1] : pattern.Prefix[0];
            if (!index.TryGetValue(key, out var patterns)) index.Add(key, patterns = new());
            patterns.Add(pattern);
        }

        internal (string Name, string Description) Find(string name, string description) =>
            names.TryGetValue((name, description), out var value) ? value : default;

        internal delegate (string Name, string Description) Lookup(string name, string description);

        internal string Translate(string formatted, Lookup liveName = null)
        {
            if (formatted.Length < minLength) return null;
            if (byFirst.TryGetValue(formatted[0], out var first))
            {
                string result = Match(first, formatted, liveName);
                if (result != null) return result;
            }
            return byLast.TryGetValue(formatted[formatted.Length - 1], out var last)
                ? Match(last, formatted, liveName) : null;
        }

        private string Match(List<Pattern> patterns, string text, Lookup liveName)
        {
            foreach (var rule in patterns)
            {
                int length = text.Length - rule.Prefix.Length - rule.Suffix.Length;
                if (length < 0 || !text.StartsWith(rule.Prefix, StringComparison.Ordinal)) continue;
                if (!rule.HasDescription)
                {
                    if (!text.EndsWith(rule.Suffix, StringComparison.Ordinal)) continue;
                    string name = text.Substring(rule.Prefix.Length, length);
                    var entry = Resolve(name, null, liveName);
                    if (entry.Name != null) return rule.BeforeName + entry.Name + rule.AfterName;
                    continue;
                }

                // Both the card name and the description can contain dots.
                for (int pos = rule.Prefix.Length; pos < text.Length; pos++)
                {
                    pos = text.IndexOf(rule.Suffix, pos, StringComparison.Ordinal);
                    if (pos < 0) break;
                    var entry = Resolve(text.Substring(rule.Prefix.Length, pos - rule.Prefix.Length),
                        text.Substring(pos + rule.Suffix.Length), liveName);
                    if (entry.Name != null) return rule.BeforeName + entry.Name + rule.AfterName + entry.Description;
                }
            }
            return null;
        }

        private (string Name, string Description) Resolve(string name, string description, Lookup liveName)
        {
            if (liveName != null)
            {
                var live = liveName(name, description);
                if (live.Name != null) return live;
            }
            return Find(name, description);
        }

        internal void Clear()
        {
            names.Clear();
            byFirst.Clear();
            byLast.Clear();
            minLength = int.MaxValue;
        }
    }
}
