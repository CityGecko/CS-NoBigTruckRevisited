// MIT License, see LICENSE.

using System.IO;
using System.Xml.Serialization;
using AlgernonCommons.XML;
using ColossalFramework.IO;

namespace NoBigTruck
{
    /// <summary>
    /// Mod settings (language, last "what's new" version, detailed logging, redirect option) via AlgernonCommons.
    /// The rules are stored separately in NoBigTruck.xml (see <see cref="RuleSettings"/>).
    /// </summary>
    [XmlRoot("NoBigTruckRevisited")]
    public sealed class ModSettings : SettingsXMLBase
    {
        private static string SettingsFile => Path.Combine(DataLocation.localApplicationData, "NoBigTruckRevisited-Settings.xml");

        /// <summary>
        /// Gets or sets a value indicating whether large trucks with raw materials or intermediate products are also
        /// refused when they look for a new target on their way (2.1). Off: they still deliver, only goods and luxury
        /// products are refused as in 2.0.
        /// </summary>
        [XmlIgnore]
        internal static bool RefuseRawRedirects { get; set; } = false;

        [XmlElement("RefuseRawMaterialRedirects")]
        public bool XmlRefuseRawRedirects { get => RefuseRawRedirects; set => RefuseRawRedirects = value; }

        /// <summary>
        /// Gets or sets a value indicating whether large trucks that Transfer Manager CE/Extended adds to importing trains,
        /// ships and planes ("Autofill") are refused (2.1, "hard mode"). Off: they are replaced by small trucks.
        /// </summary>
        [XmlIgnore]
        internal static bool RefuseImportTrucks { get; set; } = false;

        [XmlElement("RefuseImportTrucks")]
        public bool XmlRefuseImportTrucks { get => RefuseImportTrucks; set => RefuseImportTrucks = value; }

        internal static void Load() => XMLFileUtils.Load<ModSettings>(SettingsFile);

        internal static void Save() => XMLFileUtils.Save<ModSettings>(SettingsFile);
    }
}
