// MIT License, see LICENSE. Rule model and file format from MacSergey's No Big Truck.

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using AlgernonCommons;
using ColossalFramework.IO;

namespace NoBigTruck
{
    [Flags]
    public enum SourceBuildingTypes
    {
        None = 0,
        Industry = 1,
        Outside = 2,
        Warehouse = 4,
        // 2.1: extraction, processing and unique factories of the Industries DLC (warehouses stay Warehouse).
        IndustryArea = 8,
        // The sources of rule files before 2.1.
        Legacy = Industry | Outside | Warehouse,
        All = Industry | Outside | Warehouse | IndustryArea,
    }

    [Flags]
    public enum TargetBuildingTypes
    {
        None = 0,
        Low = 1,
        High = 2,
        Eco = 4,
        Leisure = 8,
        Tourist = 16,
        Industry = 32,
        Outside = 64,
        Warehouse = 128,
        Disaster = 256,
        WallToWall = 512,
        Commercial = Low | High | Eco | Leisure | Tourist | WallToWall,
        // The targets of rule files before 2.1 (commercial only).
        Legacy = Commercial,
        // Warehouse, Outside and Disaster are not offered as targets (warehouses: decision for 2.1, see docs).
        All = Commercial | Industry,
    }

    /// <summary>
    /// One delivery rule: deliveries from the source types to the target types are made by small vehicles only
    /// (optionally only for targets up to MaxLength x MaxWidth cells).
    /// </summary>
    public sealed class Rule
    {
        public SourceBuildingTypes SourceBuildings = SourceBuildingTypes.All;
        // New rules: commercial targets as before; zoned industry is ticked by the player.
        public TargetBuildingTypes TargetBuildings = TargetBuildingTypes.Commercial;
        public bool UseSize = false;
        public int MaxLength = 4;
        public int MaxWidth = 4;
    }

    /// <summary>
    /// Rules of all players, stored in %LOCALAPPDATA%\Colossal Order\Cities_Skylines\NoBigTruck.xml.
    /// Same format as No Big Truck 1.x, so existing rules are kept:
    /// &lt;Config Version="2"&gt;&lt;Rule Source="15" Target="31" UseSize="1" MaxLength="4" MaxWidth="4" /&gt;&lt;/Config&gt;
    /// Version 2 (No Big Truck Revisited 2.1) adds the source Industry area (8) and the target Zoned industry (32).
    /// A file without Version is read with the old bits only; rules with all three old sources get the new source
    /// Industry area once (luxury products to shops), then the file is saved as version 2.
    /// </summary>
    public static class RuleSettings
    {
        private const int FileVersion = 2;

        // Read by the simulation thread, changed by the options panel: always replace the whole list.
        private static volatile Rule[] rules = new Rule[0];

        public static string ConfigFile => Path.Combine(DataLocation.localApplicationData, "NoBigTruck.xml");

        public static Rule[] Rules => rules;

        public static void Load()
        {
            var list = new List<Rule>();
            try
            {
                if (!File.Exists(ConfigFile))
                {
                    Logging.KeyMessage("rule file not found, creating default rule: ", ConfigFile);
                    list.Add(new Rule());
                    rules = list.ToArray();
                    Save();
                    return;
                }

                var doc = new XmlDocument();
                doc.Load(ConfigFile);
                int version = doc.DocumentElement == null ? 0 : ReadInt(doc.DocumentElement, "Version", 0);
                int migrated = 0;
                foreach (XmlElement element in doc.GetElementsByTagName("Rule"))
                {
                    var rule = new Rule
                    {
                        SourceBuildings = (SourceBuildingTypes)ReadInt(element, "Source", (int)SourceBuildingTypes.All),
                        TargetBuildings = (TargetBuildingTypes)ReadInt(element, "Target", (int)TargetBuildingTypes.Commercial),
                        UseSize = ReadBool(element, "UseSize", false),
                        MaxLength = ReadInt(element, "MaxLength", 4),
                        MaxWidth = ReadInt(element, "MaxWidth", 4),
                    };

                    if (version < FileVersion && MigrateRule(rule))
                        migrated++;

                    list.Add(rule);
                }

                if (version < FileVersion)
                {
                    rules = list.ToArray();
                    Logging.KeyMessage("rule file version ", version, " converted to version ", FileVersion, ": ", migrated, " of ", list.Count, " rules got the new source Industry area");
                    Save();
                }
            }
            catch (Exception e)
            {
                Logging.LogException(e, "exception reading rule file ", ConfigFile);
            }

            rules = list.ToArray();
            Logging.KeyMessage("rules loaded: ", rules.Length);
        }

        // Rule from a file before 2.1: only the old bits count, so no stray bit of an old 1.x file switches on a new
        // type. A rule with all old sources meant "from everywhere" and also gets the new source Industry area.
        // New targets stay off: what was not ticked is not switched on. Returns true if the source was extended.
        private static bool MigrateRule(Rule rule)
        {
            rule.SourceBuildings &= SourceBuildingTypes.Legacy;
            rule.TargetBuildings &= TargetBuildingTypes.Legacy;
            if (rule.SourceBuildings != SourceBuildingTypes.Legacy)
                return false;

            rule.SourceBuildings |= SourceBuildingTypes.IndustryArea;
            return true;
        }

        /// <summary>Saves the rules; returns false if the file could not be written.</summary>
        public static bool Save()
        {
            try
            {
                var doc = new XmlDocument();
                doc.AppendChild(doc.CreateXmlDeclaration("1.0", "utf-8", null));
                XmlElement root = doc.CreateElement("Config");
                root.SetAttribute("Version", FileVersion.ToString());
                doc.AppendChild(root);
                foreach (Rule rule in rules)
                {
                    XmlElement element = doc.CreateElement("Rule");
                    element.SetAttribute("Source", ((int)rule.SourceBuildings).ToString());
                    element.SetAttribute("Target", ((int)rule.TargetBuildings).ToString());
                    element.SetAttribute("UseSize", rule.UseSize ? "1" : "0");
                    element.SetAttribute("MaxLength", rule.MaxLength.ToString());
                    element.SetAttribute("MaxWidth", rule.MaxWidth.ToString());
                    root.AppendChild(element);
                }

                doc.Save(ConfigFile);
                return true;
            }
            catch (Exception e)
            {
                Logging.LogException(e, "exception saving rule file ", ConfigFile);
                return false;
            }
        }

        /// <summary>Replaces the rule list (copy-on-write for the simulation thread) and saves it.</summary>
        public static bool Set(IEnumerable<Rule> newRules)
        {
            rules = new List<Rule>(newRules).ToArray();
            return Save();
        }

        private static int ReadInt(XmlElement element, string name, int defaultValue) =>
            int.TryParse(element.GetAttribute(name), out int value) ? value : defaultValue;

        private static bool ReadBool(XmlElement element, string name, bool defaultValue)
        {
            string value = element.GetAttribute(name);
            if (string.IsNullOrEmpty(value))
                return defaultValue;
            return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
