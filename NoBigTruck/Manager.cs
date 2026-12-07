using ColossalFramework;
using ColossalFramework.Math;
using ColossalFramework.UI;
using HarmonyLib;
using AlgernonCommons;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

namespace NoBigTruck
{
    public static class Manager
    {
        private delegate int GetTransferIndexDelegate(ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level);
        private delegate FastList<ushort>[] GetTransferVehiclesDelegate(VehicleManager manager);

        private static GetTransferIndexDelegate GetTransferIndex { get; } 
        private static GetTransferVehiclesDelegate GetTransferVehicles { get; }

        private static Dictionary<int, List<VehicleInfo>> NoBigTrucks { get; } = new Dictionary<int, List<VehicleInfo>>();

        // Transfer indices already reported as "no small vehicles" (once per index until the vehicle lists change).
        private static HashSet<int> ReportedWithoutSmall { get; } = new HashSet<int>();

        static Manager()
        {
            GetTransferIndex = AccessTools.MethodDelegate<GetTransferIndexDelegate>(AccessTools.Method(typeof(VehicleManager), "GetTransferIndex"));

            var definition = new DynamicMethod("GetTransferVehicles", typeof(FastList<ushort>[]), new Type[1] { typeof(VehicleManager) }, true);
            var generator = definition.GetILGenerator();

            generator.Emit(OpCodes.Ldarg_0);
            generator.Emit(OpCodes.Ldfld, AccessTools.Field(typeof(VehicleManager), "m_transferVehicles"));
            generator.Emit(OpCodes.Ret);

            GetTransferVehicles = (GetTransferVehiclesDelegate)definition.CreateDelegate(typeof(GetTransferVehiclesDelegate));
        }

        public static void RefreshTransferVehicles()
        {
#if DEBUG
            Logging.Message(nameof(RefreshTransferVehicles));
#endif
            NoBigTrucks.Clear();
            ReportedWithoutSmall.Clear();
        }

        /// <summary>
        /// Industry cargo No Big Truck filters (2.1): goods, luxury products, raw materials and intermediate products.
        /// Which of them a rule affects follows from its target types (shops receive goods and luxury products, zoned
        /// industry raw materials and intermediate products). Fish and mail are left to the game.
        /// </summary>
        public static bool IsIndustryCargo(TransferManager.TransferReason material)
        {
            switch (material)
            {
                case TransferManager.TransferReason.Goods:
                case TransferManager.TransferReason.LuxuryProducts:
                case TransferManager.TransferReason.Ore:
                case TransferManager.TransferReason.Coal:
                case TransferManager.TransferReason.Oil:
                case TransferManager.TransferReason.Petrol:
                case TransferManager.TransferReason.Grain:
                case TransferManager.TransferReason.Food:
                case TransferManager.TransferReason.Logs:
                case TransferManager.TransferReason.Lumber:
                case TransferManager.TransferReason.Glass:
                case TransferManager.TransferReason.Metals:
                case TransferManager.TransferReason.Paper:
                case TransferManager.TransferReason.PlanedTimber:
                case TransferManager.TransferReason.Petroleum:
                case TransferManager.TransferReason.Plastics:
                case TransferManager.TransferReason.Flours:
                case TransferManager.TransferReason.AnimalProducts:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Finished products for shops: a large truck with these is always refused on a redirect (as in 2.0).</summary>
        public static bool IsFinishedGoods(TransferManager.TransferReason material) =>
            material == TransferManager.TransferReason.Goods || material == TransferManager.TransferReason.LuxuryProducts;
        public static void AVOCheckChanged(UIComponent component, UICheckBox ___m_isLargeVehicle)
        {
            if (component == ___m_isLargeVehicle)
                RefreshTransferVehicles();
        }

        private static List<VehicleInfo> GetVehicle(int transferIndex)
        {
            if (!NoBigTrucks.TryGetValue(transferIndex, out List<VehicleInfo> vehicles))
            {
                vehicles = new List<VehicleInfo>();
                NoBigTrucks[transferIndex] = vehicles;

                var fastList = GetTransferVehicles(Singleton<VehicleManager>.instance)[transferIndex];
                if (fastList == null)
                    return vehicles;

                foreach (var index in fastList)
                {
                    var vehicleInfo = PrefabCollection<VehicleInfo>.GetPrefab(index);
                    if (!vehicleInfo.m_isLargeVehicle)
                        vehicles.Add(vehicleInfo);
                }
#if DEBUG
                Logging.Message($"Transfer index {transferIndex}: {vehicles.Count} Vehicles");
#endif
            }

            return vehicles;
        }
        public static VehicleInfo GetRandomVehicleInfo(VehicleManager manager, ref Randomizer r, ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level, ushort sourceBuildingId, ushort targetBuildingId, TransferManager.TransferReason material)
        {
            if (IsIndustryCargo(material))
            {

                var selectVehicle = default(VehicleInfo);
#if DEBUG
                var log = $"\n\tGet vehicle: source={sourceBuildingId}; target={targetBuildingId};";
                if (CheckRules(sourceBuildingId, targetBuildingId, ref log))
#else
                if (CheckRules(sourceBuildingId, targetBuildingId))
#endif
                {
                    selectVehicle = GetSmallVehicle(ref r, service, subService, level, material);
#if DEBUG
                    if (selectVehicle == null)
                        log += "No one no big truck";
#endif
                }

                selectVehicle ??= manager.GetRandomVehicleInfo(ref r, service, subService, level);
#if DEBUG
                log += $"\n\t{(selectVehicle != null ? $"Selected vehicle: { selectVehicle.name}" : "Vehicle not found")}";
                Logging.Message(log);
#endif
                return selectVehicle;
            }
            else
                return manager.GetRandomVehicleInfo(ref r, service, subService, level);
        }

        /// <summary>Random vehicle of this class that is not marked as large; null (reported once in the log) if there is none.</summary>
        public static VehicleInfo GetSmallVehicle(ref Randomizer r, ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level, TransferManager.TransferReason material)
        {
            var transferIndex = GetTransferIndex(service, subService, level);
            var noBigTrucks = GetVehicle(transferIndex);
            if (noBigTrucks.Count > 0)
                return noBigTrucks[r.Int32((uint)noBigTrucks.Count)];

            ReportNoSmallVehicles(transferIndex, service, subService, level, material);
            return null;
        }

        // A rule applies, but every vehicle of this class is marked as large: the game's choice (a large one) is used.
        // Players often think No Big Truck is broken here, so it is written to the log once per class.
        private static void ReportNoSmallVehicles(int transferIndex, ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level, TransferManager.TransferReason material)
        {
            var fastList = GetTransferVehicles(Singleton<VehicleManager>.instance)[transferIndex];
            if (fastList == null || fastList.m_size == 0 || !ReportedWithoutSmall.Add(transferIndex))
                return;

            Logging.KeyMessage("no small vehicles for ", material, " (vehicle class ", service, " / ", subService, " / ", level, ", ", fastList.m_size,
                " vehicles, all marked as Large Vehicle in Advanced Vehicle Options) - large vehicles keep being used");
        }

        // Called instead of WarehouseAI.GetTransferVehicleService by warehouses, warehouse stations and the
        // extraction/processing buildings of the Industries DLC (transpiler pushes the dispatching building and offer.Building).
        public static VehicleInfo GetTransferVehicleService(TransferManager.TransferReason material, ItemClass.Level level, ref Randomizer randomizer, ushort sourceBuildingId, ushort targetBuildingId)
        {
            var vehicleInfo = WarehouseAI.GetTransferVehicleService(material, level, ref randomizer);

            if (vehicleInfo == null)
                return null;
            else
                return GetRandomVehicleInfo(Singleton<VehicleManager>.instance, ref randomizer, vehicleInfo.GetService(), vehicleInfo.GetSubService(), level, sourceBuildingId, targetBuildingId, material);
        }

        public static bool IsRestrictedTarget(ushort sourceBuildingId, ushort targetBuildingId)
        {
            if (sourceBuildingId == 0 || targetBuildingId == 0 || GetBuildingInfo(sourceBuildingId)?.m_class == null || GetBuildingInfo(targetBuildingId)?.m_class == null)
                return false;
#if DEBUG
            var log = $"\n\tRefuse new target for large vehicle? source={sourceBuildingId}; target={targetBuildingId};";
            var result = CheckRules(sourceBuildingId, targetBuildingId, ref log);
            Logging.Message(log + $"\n\t{(result ? "Refused" : "Allowed")}");
            return result;
#else
            return CheckRules(sourceBuildingId, targetBuildingId);
#endif
        }

#if DEBUG
        public static bool CheckRules(ushort sourceBuildingId, ushort targetBuildingId, ref string log)
#else
        public static bool CheckRules(ushort sourceBuildingId, ushort targetBuildingId)
#endif
        {
            var sourceType = GetSourceBuildings(sourceBuildingId, out var _);
            var targetType = GetTargetBuildings(targetBuildingId, out var targetBuildingInfo);

            var buildingLength = targetBuildingInfo.m_cellLength;
            var buildingWidth = targetBuildingInfo.m_cellWidth;

            var result = (SourceBuildingTypes.All & sourceType) != 0 && (TargetBuildingTypes.All & targetType) != 0 && RuleSettings.Rules.Any(CheckRule);
#if DEBUG
            log += $"\n\tCheck rules: result={result}; source={sourceType}; target={targetType}; length={buildingLength}; width={buildingWidth}; ";
#endif
            return result;

            bool CheckRule(Rule rule)
            {
                if ((rule.SourceBuildings & sourceType) == 0 || (rule.TargetBuildings & targetType) == 0)
                    return false;
                else if (!rule.UseSize)
                    return true;
                else
                    return buildingLength <= rule.MaxLength && buildingWidth <= rule.MaxWidth;
            }
        }
        static BuildingInfo GetBuildingInfo(ushort buildingId) => Singleton<BuildingManager>.instance.m_buildings.m_buffer[buildingId].Info;
        // 2.1: by building AI first (subclasses of other mods included), then by service as before.
        static SourceBuildingTypes GetSourceBuildings(ushort id, out BuildingInfo buildingInfo)
        {
            buildingInfo = GetBuildingInfo(id);

            switch (buildingInfo.m_buildingAI)
            {
                case WarehouseAI:
                case WarehouseStationAI:
                    return SourceBuildingTypes.Warehouse;
                case ExtractingFacilityAI:
                case ProcessingFacilityAI:
                    return SourceBuildingTypes.IndustryArea;
                case OutsideConnectionAI:
                    return SourceBuildingTypes.Outside;
                case IndustrialBuildingAI:
                case IndustrialExtractorAI:
                    return SourceBuildingTypes.Industry;
            }

            return buildingInfo.m_class.m_service switch
            {
                ItemClass.Service.Road or ItemClass.Service.PublicTransport => SourceBuildingTypes.Outside,
                ItemClass.Service.PlayerIndustry => SourceBuildingTypes.IndustryArea,
                ItemClass.Service.Industrial => SourceBuildingTypes.Industry,
                _ => SourceBuildingTypes.None,
            };
        }
        static TargetBuildingTypes GetTargetBuildings(ushort id, out BuildingInfo buildingInfo)
        {
            buildingInfo = GetBuildingInfo(id);

            return buildingInfo.m_class switch
            {
                { m_subService: ItemClass.SubService.CommercialLow } => TargetBuildingTypes.Low,
                { m_subService: ItemClass.SubService.CommercialHigh } => TargetBuildingTypes.High,
                { m_subService: ItemClass.SubService.CommercialEco } => TargetBuildingTypes.Eco,
                { m_subService: ItemClass.SubService.CommercialLeisure } => TargetBuildingTypes.Leisure,
                { m_subService: ItemClass.SubService.CommercialTourist } => TargetBuildingTypes.Tourist,
                { m_subService: ItemClass.SubService.CommercialWallToWall } => TargetBuildingTypes.WallToWall,
                { m_service: ItemClass.Service.Road } or { m_service: ItemClass.Service.PublicTransport} => TargetBuildingTypes.Outside,
                { m_service: ItemClass.Service.PlayerIndustry } => TargetBuildingTypes.Warehouse,
                { m_service: ItemClass.Service.Industrial } => TargetBuildingTypes.Industry,
                { m_service: ItemClass.Service.Disaster } => TargetBuildingTypes.Disaster,
                _ => TargetBuildingTypes.None,
            };
        }
    }
}
