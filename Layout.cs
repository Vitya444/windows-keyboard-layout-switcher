using System;
using System.Collections.Generic;
using System.Text;

namespace LayoutSwitch
{
    internal static class Layout
    {
        private const string English = "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./"
            + "~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?";
        private const string Russian = "ё1234567890-=йцукенгшщзхъ\\фывапролджэячсмитьбю."
            + "Ё!\"№;%:?*()_+ЙЦУКЕНГШЩЗХЪ/ФЫВАПРОЛДЖЭЯЧСМИТЬБЮ,";
        private static readonly Dictionary<char, char> ToRussian = BuildMap(English, Russian);
        private static readonly Dictionary<char, char> ToEnglish = BuildMap(Russian, English);

        private static Dictionary<char, char> BuildMap(string from, string to)
        {
            if (from.Length != to.Length)
                throw new InvalidOperationException("Keyboard maps have different lengths.");

            var map = new Dictionary<char, char>();
            for (int i = 0; i < from.Length; i++)
                map.Add(from[i], to[i]);
            return map;
        }

        internal static string Convert(string text)
        {
            int english = 0;
            int russian = 0;
            bool? firstIsEnglish = null;
            foreach (char character in text)
            {
                if (!char.IsLetter(character))
                    continue;

                if (ToRussian.ContainsKey(character))
                {
                    english++;
                    if (!firstIsEnglish.HasValue)
                        firstIsEnglish = true;
                }
                if (ToEnglish.ContainsKey(character))
                {
                    russian++;
                    if (!firstIsEnglish.HasValue)
                        firstIsEnglish = false;
                }
            }

            if (!firstIsEnglish.HasValue)
                return text;

            bool toRussian = english == russian ? firstIsEnglish.Value : english > russian;
            Dictionary<char, char> map = toRussian ? ToRussian : ToEnglish;
            var converted = new StringBuilder(text.Length);
            foreach (char character in text)
            {
                char replacement;
                converted.Append(map.TryGetValue(character, out replacement) ? replacement : character);
            }
            return converted.ToString();
        }
    }
}
