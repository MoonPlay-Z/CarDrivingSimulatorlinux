using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Datos del garaje (remotefile_garage.json) y mapeo car_id -> prefab de coche.
    /// </summary>
    public class CarInfo
    {
        public string id;      // ej. "car_043"
        public string name;    // ej. "Challenge Car"
        public bool owned;
        public bool isActive;
        public string price;   // ej. "(SC)14000"
        public string prefabName;
    }

    /// <summary>
    /// Parser minimo para el JSON plano del juego (evita dependencias externas).
    /// </summary>
    public static class JsonParser
    {
        public static object Parse(string s)
        {
            int i = 0;
            SkipWs(s, ref i);
            object v = ParseValue(s, ref i);
            return v;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (i + 4 <= s.Length && s.Substring(i, 4) == "true") { i += 4; return true; }
            if (i + 5 <= s.Length && s.Substring(i, 5) == "false") { i += 5; return false; }
            if (i + 4 <= s.Length && s.Substring(i, 4) == "null") { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            string num = s.Substring(start, i - start);
            if (double.TryParse(num, out double d)) return d;
            return num;
        }

        static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var map = new Dictionary<string, object>();
            i++; // '{'
            SkipWs(s, ref i);
            if (s[i] == '}') { i++; return map; }
            while (true)
            {
                SkipWs(s, ref i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                i++; // ':'
                object val = ParseValue(s, ref i);
                map[key] = val;
                SkipWs(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                break;
            }
            return map;
        }

        static List<object> ParseArray(string s, ref int i)
        {
            var list = new List<object>();
            i++; // '['
            SkipWs(s, ref i);
            if (s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                break;
            }
            return list;
        }

        static string ParseString(string s, ref int i)
        {
            i++; // '"'
            var sb = new System.Text.StringBuilder();
            while (s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length) { sb.Append(s[i + 1]); i += 2; continue; }
                sb.Append(s[i]); i++;
            }
            i++; // '"'
            return sb.ToString();
        }
    }

    public static class CarGarage
    {
        static List<CarInfo> cached;

        /// <summary>
        /// Carga el garaje y, si se dan candidatos de nombres de assets,
        /// resuelve el prefab de cada coche.
        /// </summary>
        public static List<CarInfo> Load(List<string> candidateNames)
        {
            var result = new List<CarInfo>();
            string path = Path.Combine(Application.streamingAssetsPath, "Data", "remotefile_garage.json");
            if (!File.Exists(path)) return result;
            string rootJson = File.ReadAllText(path);
            var root = JsonParser.Parse(rootJson) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("garage_config", out var garageVal)) return result;
            if (garageVal is not List<object> garage) return result;

            foreach (var item in garage)
            {
                var o = item as Dictionary<string, object>;
                if (o == null) continue;
                if (!(o.TryGetValue("car_id", out var idv) && idv is string id)) continue;
                var ci = new CarInfo();
                ci.id = id;
                ci.name = GetString(o, "car_name");
                ci.owned = GetBool(o, "is_owned");
                ci.isActive = GetBool(o, "is_active");
                ci.price = GetString(o, "price");
                ci.prefabName = FindPrefab(id, candidateNames);
                result.Add(ci);
            }
            cached = result;
            return result;
        }

        public static CarInfo Find(string carId)
        {
            if (cached != null)
            {
                foreach (var c in cached) if (c.id == carId) return c;
                return null;
            }
            foreach (var c in Load(null)) if (c.id == carId) return c;
            return null;
        }

        static string GetString(Dictionary<string, object> o, string k)
        {
            return o.TryGetValue(k, out var v) && v is string s ? s : "";
        }

        static bool GetBool(Dictionary<string, object> o, string k)
        {
            return o.TryGetValue(k, out var v) && v is bool b ? b : false;
        }

        /// <summary>
        /// Busca un nombre de asset cuyo contiene el token del car_id (ej. "car_043" -> "car-043").
        /// </summary>
        static string FindPrefab(string carId, List<string> candidateNames)
        {
            if (candidateNames != null)
            {
                string token = carId.Replace("_", "-");
                string best = null;
                int bestScore = int.MinValue;
                foreach (var n in candidateNames)
                {
                    if (n == null || !n.Contains(token)) continue;
                    string file = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
                    if (!file.EndsWith(".prefab")) continue;

                    int score = 0;
                    if (file.StartsWith("p_car")) score += 40;
                    if (file.Contains("dummy")) score -= 60;
                    if (file.Contains("extramesh") || file.Contains("megaskin") || file.Contains("extra")) score -= 40;
                    if (file.Contains("_body") || file.Contains("_detail") || file.Contains("_flares")) score -= 30;
                    if (score > bestScore) { bestScore = score; best = n; }
                }
                if (best != null) return best;
            }

            // Fallback: buscar directamente en StreamingAssets/Placeholders
            string fallbackPath = Path.Combine(Application.streamingAssetsPath, "Placeholders", $"P-{carId}.prefab");
            if (File.Exists(fallbackPath))
            {
                return fallbackPath;
            }

            // También probar con guión: P-car-{carId.Replace("_", "-")}.prefab
            string fallbackToken = carId.Replace("_", "-");
            fallbackPath = Path.Combine(Application.streamingAssetsPath, "Placeholders", $"P-{fallbackToken}.prefab");
            if (File.Exists(fallbackPath))
            {
                return fallbackPath;
            }

            return null;
        }
    }
}
