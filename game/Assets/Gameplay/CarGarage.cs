//=============================================================================
// CarGarage.cs - Sistema de garaje para Extreme Car Driving Simulator
// Maneja el cargado de coches desde remotefile_garage.json y resoluci-n de prefabs
//=============================================================================
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Datos de un coche en el garaje
    /// </summary>
    public class CarInfo
    {
        public string id;          // ej. "car_043"
        public string name;        // ej. "Challenge Car"
        public bool owned;
        public bool isActive;
        public string price;
        public string prefabName; // Nombre del prefab a instanciar
    }

    /// <summary>
    /// Parser minimal para el JSON del garaje (sin dependencias externas)
    /// </summary>
    public static class JsonParser
    {
        public static object Parse(string s) { throw new System.NotImplementedException(); }
        static void SkipWs(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object ParseValue(string s, ref int i) { throw new System.NotImplementedException(); }
        static string ParseString(string s, ref int i) { throw new System.NotImplementedException(); }
    }

    public static class CarGarage
    {
        // Cache de coches cargados
        static List<CarInfo> cachedCars = new List<CarInfo>();

        //=====================================================================
        // Mtodo auxiliar: Buscar prefab en StreamingAssets/Placeholders
        //=====================================================================
        static string FindPlaceholderPrefab(string carId)
        {
            // Probar formato: P-car-000.prefab (con guin en el ID)
            string path1 = Path.Combine(Application.streamingAssetsPath, "Placeholders", "P-" + carId + ".prefab");
            if (File.Exists(path1)) return path1;

            // Probar formato: P-car-000.prefab (ID con guin en lugar de guion bajo)
            string idToken = carId.Replace("_", "-");
            string path2 = Path.Combine(Application.streamingAssetsPath, "Placeholders", "P-" + idToken + ".prefab");
            if (File.Exists(path2)) return path2;

            return null;
        }

        //=====================================================================
        // Cargar el garaje desde remotefile_garage.json
        //=====================================================================
        public static List<CarInfo> Load(List<string> candidateNames)
        {
            var result = new List<CarInfo>();
            string path = Path.Combine(Application.streamingAssetsPath, "Data", "remotefile_garage.json");

            if (!File.Exists(path))
            {
                Debug.LogError("[CarGarage] No se encuentra remotefile_garage.json en: " + path);
                return result;
            }

            string rootJson = File.ReadAllText(path);

            // Parsing simplificado del JSON - buscar car_id y car_name
            // En un entorno real usaramos JsonUtility, pero aqui usamos parsing bsico
            var lines = rootJson.Split('\n');
            bool inGarageConfig = false;
            int garageConfigLine = -1;

            // Encontrar la lnea del garage_config
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Contains("\"garage_config\""))
                {
                    garageConfigLine = i;
                    break;
                }
            }

            if (garageConfigLine >= 0)
            {
                // Colectar lneas hasta el siguiente objeto de nivel superior
                int startLine = garageConfigLine + 1;
                int endLine = startLine;

                // Buscar el cierre del objeto garaje_config
                int braceCount = 0;
                bool foundClose = false;

                for (int i = startLine; i < lines.Length; i++)
                {
                    string line = lines[i];
                    braceCount += CountBraces(line);

                    if (braceCount == 0 && i > startLine && !line.Trim().StartsWith("//"))
                    {
                        endLine = i;
                        foundClose = true;
                        break;
                    }
                }

                if (!foundClose) endLine = startLine + 50; // Limite de seguridad

                // Parsing simplificado: extraer car_id y car_name de cada entrada
                for (int i = startLine; i < endLine; i++)
                {
                    string line = lines[i];
                    var ci = new CarInfo();

                    // Extraer car_id
                    int idStart = line.IndexOf("\"car_id\"");
                    if (idStart >= 0)
                    {
                        int colonStart = line.IndexOf(":", idStart) + 1;
                        int quoteStart = line.IndexOf("\"", colonStart + 1);
                        int quoteEnd = line.IndexOf("\"", quoteStart + 1);
                        if (quoteEnd > quoteStart)
                        {
                            ci.id = line.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
                        }
                    }

                    // Extraer car_name
                    int nameStart = line.IndexOf("\"car_name\"");
                    if (nameStart >= 0)
                    {
                        int colonStart = line.IndexOf(":", nameStart) + 1;
                        int quoteStart = line.IndexOf("\"", colonStart + 1);
                        int quoteEnd = line.IndexOf("\"", quoteStart + 1);
                        if (quoteEnd > quoteStart)
                        {
                            ci.name = line.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
                        }
                    }

                    // Extraer is_owned
                    int ownedStart = line.IndexOf("\"is_owned\"");
                    if (ownedStart >= 0)
                    {
                        int colonStart = line.IndexOf(":", ownedStart) + 1;
                        if (line.Substring(colonStart + 1).Trim().StartsWith("true"))
                            ci.owned = true;
                        else
                            ci.owned = false;
                    }

                    // Extraer is_active
                    int activeStart = line.IndexOf("\"is_active\"");
                    if (activeStart >= 0)
                    {
                        int colonStart = line.IndexOf(":", activeStart) + 1;
                        if (line.Substring(colonStart + 1).Trim().StartsWith("true"))
                            ci.isActive = true;
                        else
                            ci.isActive = false;
                    }

                    // Extraer price
                    int priceStart = line.IndexOf("\"price\"");
                    if (priceStart >= 0)
                    {
                        int colonStart = line.IndexOf(":", priceStart) + 1;
                        int quoteStart = line.IndexOf("\"", colonStart + 1);
                        int quoteEnd = line.IndexOf("\"", quoteStart + 1);
                        if (quoteEnd > quoteStart)
                        {
                            ci.price = line.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
                        }
                    }

                    // Buscar prefab en placeholders como fallback
                    ci.prefabName = FindPlaceholderPrefab(ci.id);

                    result.Add(ci);
                }
            }

            cachedCars = result;
            return result;
        }

        //=====================================================================
        // Contar parntesis en una lnea para tracking de bloques
        //=====================================================================
        static int CountBraces(string line)
        {
            int count = 0;
            foreach (char c in line)
            {
                if (c == '{') count++;
                if (c == '}') count--;
            }
            return count;
        }

        //=====================================================================
        // Buscar un prefab por su car_id
        //=====================================================================
        public static CarInfo Find(string carId)
        {
            if (cachedCars.Count > 0) { foreach (var c in cachedCars) if (c.id == carId) return c; }

            // Cargar si no estn en cache
            foreach (var c in Load(null)) if (c.id == carId) return c;
            return null;
        }

        //=====================================================================
        // Helper: Encontrar placeholder en StreamingAssets/Placeholders
        //=====================================================================
        static string FindPlaceholderPrefab(string carId)
        {
            // Probar formato: P-car-000.prefab (ID con guin)
            string path1 = Path.Combine(Application.streamingAssetsPath, "Placeholders", "P-" + carId + ".prefab");
            if (File.Exists(path1)) return path1;

            // Probar formato: P-car-000.prefab (ID con guion en lugar de guion bajo)
            string idToken = carId.Replace("_", "-");
            string path2 = Path.Combine(Application.streamingAssetsPath, "Placeholders", "P-" + idToken + ".prefab");
            if (File.Exists(path2)) return path2;

            return null;
        }

        //=====================================================================
        // Buscar un prefab entre los nombres de assets candidatos
        //=====================================================================
        static string FindPrefab(string carId, List<string> candidateNames)
        {
            if (candidateNames == null) return null;

            // Token para buscar en nombres de assets
            string searchToken = carId.Replace("_", "-");

            string bestMatch = null;
            int bestScore = -1;

            foreach (string candidate in candidateNames)
            {
                if (string.IsNullOrEmpty(candidate)) continue;

                // Extraer el nombre de archivo de la ruta completa
                string fileName = candidate.Substring(candidate.LastIndexOf('/') + 1);
                string fileLower = fileName.ToLowerInvariant();

                // Verificar que el nombre contiene el token del car_id
                if (!fileLower.Contains(searchToken.ToLower())) continue;

                // Solo considerar archivos .prefab
                if (!fileLower.EndsWith(".prefab")) continue;

                // Calcular puntuacin de coincidencia
                int score = 0;

                // Bonus alto si empieza con p_car
                if (fileName.StartsWith("p_car")) score += 50;

                // Penalizacin si contiene palabras que indican que no es el coche correcto
                if (fileLower.Contains("dummy")) score -= 30;
                if (fileLower.Contains("extra")) score -= 20;
                if (fileLower.Contains("megaskin")) score -= 20;

                // Si la puntuacin es positiva, es un candidato
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = candidate;
                }
            }

            return bestMatch;
        }
    }
}
