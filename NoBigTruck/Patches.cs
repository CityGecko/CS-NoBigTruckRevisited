// MIT License, see LICENSE. Original code by MacSergey (No Big Truck), Vehicle Selector support by Will,
// game 1.21 updates and the rerouting prefix by CityGecko (Tim).

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework.Math;
using HarmonyLib;

namespace NoBigTruck
{
    /// <summary>
    /// Harmony patch methods. Applied by <see cref="Patcher"/>.
    /// </summary>
    public static class Patches
    {
        private static MethodInfo ReplaceMethod { get; }
        static Patches()
        {
            ReplaceMethod = AccessTools.Method(typeof(VehicleManager), nameof(VehicleManager.GetRandomVehicleInfo), new Type[] { typeof(Randomizer).MakeByRefType(), typeof(ItemClass.Service), typeof(ItemClass.SubService), typeof(ItemClass.Level) });
        }

        public static IEnumerable<CodeInstruction> StartTransfer_Transpiler(MethodBase original, ILGenerator generator, IEnumerable<CodeInstruction> instructions)
        {
            if (Plugins.IsVehicleSelectorEnabled && original.DeclaringType != typeof(OutsideConnectionAI))
            {
                foreach (var instruction in instructions)
                    yield return instruction;
                yield break;
            }

            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Callvirt && instruction.operand == ReplaceMethod)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_S, original.IsStatic ? 0 : 1);
                    yield return new CodeInstruction(OpCodes.Ldarga_S, original.IsStatic ? 3 : 4);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(TransferManager.TransferOffer), nameof(TransferManager.TransferOffer.Building)));
                    yield return new CodeInstruction(OpCodes.Ldarg_S, original.IsStatic ? 2 : 3);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Manager), nameof(Manager.GetRandomVehicleInfo)));
                }
                else
                    yield return instruction;
            }
        }
        // Warehouses, warehouse stations (2.1) and the extraction/processing buildings of the Industries DLC (2.1, incl.
        // unique factories): all call WarehouseAI.GetTransferVehicleService with (buildingID, data, material, offer).
        // Vehicle Selector replaces the same call in all of them except warehouse stations; there No Big Truck leaves the
        // code alone and filters in VehicleManager_GetRandomVehicleInfo_Prefix instead.
        public static IEnumerable<CodeInstruction> WarehouseAI_StartTransfer_Transpiler(MethodBase original, ILGenerator generator, IEnumerable<CodeInstruction> instructions)
        {
            if (Plugins.IsVehicleSelectorEnabled && original.DeclaringType != typeof(WarehouseStationAI))
            {
                foreach (var instruction in instructions)
                    yield return instruction;
                yield break;
            }

            var method = AccessTools.Method(typeof(WarehouseAI), nameof(WarehouseAI.GetTransferVehicleService));
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && instruction.operand == method)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_S, 1);
                    yield return new CodeInstruction(OpCodes.Ldarga_S, 4);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(TransferManager.TransferOffer), nameof(TransferManager.TransferOffer.Building)));
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Manager), nameof(Manager.GetTransferVehicleService)));
                }
                else
                    yield return instruction;
            }
        }
        public static IEnumerable<CodeInstruction> CargoTruckAI_ChangeVehicleType_Transpiler(MethodBase original, ILGenerator generator, IEnumerable<CodeInstruction> instructions)
        {
            if (Plugins.IsVehicleSelectorEnabled)
            {
                foreach (var instruction in instructions)
                    yield return instruction;
                yield break;
            }

            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Callvirt && instruction.operand == ReplaceMethod)
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_S, 6);
                    yield return new CodeInstruction(OpCodes.Ldloc_S, 7);
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Vehicle), nameof(Vehicle.m_transferType)));
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Manager), nameof(Manager.GetRandomVehicleInfo)));
                }
                else
                    yield return instruction;
            }
        }

        // A loaded cargo truck that lost its target (rest of the load after a partial delivery, arrival from a
        // cargo train/ship at the destination station, target gone) offers itself to the TransferManager and
        // gets a new target here - no vehicle is selected, so the GetRandomVehicleInfo patches never see it.
        // Large vehicles must not be sent to buildings covered by a rule: the target is refused, the truck keeps
        // waiting and, as in vanilla when no target is found, returns with its load after a short time.
        // 2.1: goods and luxury products are always refused; raw materials and intermediate products only with the
        // option "refuse redirects of raw materials" - by default such a truck still delivers (supply first).
        // No new offer is added here on purpose: this runs inside TransferManager's matching loop.
        // Not applied while a building dispatches a NEW truck (see DispatchPrefix): there the vehicle selection
        // (No Big Truck, or Vehicle Selector which takes precedence) has already decided.
        // Transfer Manager CE/Extended ("Autofill") adds trucks to importing cargo trains, ships and planes; they get their
        // target here while still on board and without a source building. Its prefix sets the target itself and skips
        // the game's method, so this one has to run first.
        [HarmonyPriority(Priority.High)]
        public static bool CargoTruckAI_StartTransfer_Prefix(ushort vehicleID, ref Vehicle data, TransferManager.TransferReason material, TransferManager.TransferOffer offer)
        {
            if (dispatchDepth > 0)
                return true;

            if (material != (TransferManager.TransferReason)data.m_transferType || (data.m_flags & Vehicle.Flags.WaitingTarget) == 0)
                return true;

            if (!Manager.IsIndustryCargo(material))
                return true;

            var info = data.Info;
            if (info == null || !info.m_isLargeVehicle)
                return true;

            if (data.m_sourceBuilding == 0 && data.m_cargoParent != 0)
                return AllowTruckOnBoard(vehicleID, ref data, info, material, offer.Building);

            if (!Manager.IsFinishedGoods(material) && !ModSettings.RefuseRawRedirects)
                return true;

            return !Manager.IsRestrictedTarget(data.m_sourceBuilding, offer.Building);
        }

        // A large Autofill truck of Transfer Manager CE/Extended (see above) gets a target. Its source is the one of the
        // carrying train, ship or plane (the outside connection). If a rule applies, the truck becomes a small one:
        // refused trucks apply again and again and use up the buyers' offers (measured: 14 % of the shops' offers).
        // The truck is still on board: not spawned, without trailers and path, so changing its type is safe.
        // Without a small truck the large one is used, as for normal deliveries. "Hard mode" refuses instead.
        private static bool AllowTruckOnBoard(ushort vehicleID, ref Vehicle data, VehicleInfo info, TransferManager.TransferReason material, ushort target)
        {
            ushort source = VehicleManager.instance.m_vehicles.m_buffer[data.m_cargoParent].m_sourceBuilding;
            if (!Manager.IsRestrictedTarget(source, target))
                return true;

            if (ModSettings.RefuseImportTrucks)
                return false;

            if ((data.m_flags & Vehicle.Flags.Spawned) != 0 || data.m_trailingVehicle != 0 || data.m_path != 0)
                return true;

            VehicleInfo small = Manager.GetSmallVehicle(ref SimulationManager.instance.m_randomizer, info.GetService(), info.GetSubService(), info.GetClassLevel(), material);
            if (small != null && small.m_vehicleAI is CargoTruckAI ai)
            {
                data.Info = small;
                data.m_transferSize = (ushort)Math.Min(data.m_transferSize, ai.m_cargoCapacity);
                ai.FrameDataUpdated(vehicleID, ref data, ref data.m_frame0);
            }

            return true;
        }

        // > 0 while IndustrialBuildingAI/IndustrialExtractorAI/WarehouseAI/WarehouseStationAI/ExtractingFacilityAI/
        // ProcessingFacilityAI.StartTransfer or OutsideConnectionAI.StartConnectionTransferImpl runs, i.e. while a
        // building creates and sends a new truck.
        [ThreadStatic]
        private static int dispatchDepth;

        // The delivery being dispatched (valid while dispatchDepth == 1).
        [ThreadStatic]
        private static ushort dispatchSource;
        [ThreadStatic]
        private static ushort dispatchTarget;
        [ThreadStatic]
        private static TransferManager.TransferReason dispatchMaterial;

        public static void DispatchPrefix(ushort buildingID, TransferManager.TransferReason material, TransferManager.TransferOffer offer)
        {
            if (++dispatchDepth != 1)
                return;

            dispatchSource = buildingID;
            dispatchTarget = offer.Building;
            dispatchMaterial = material;
        }

        // Only applied while Vehicle Selector is enabled (2.1). Vehicle Selector picks from the player's list for the
        // building (see VehicleSelector_ChooseVehicle_Postfix); only without such a list it falls back to the game's
        // random choice, i.e. to this method.
        public static bool VehicleManager_GetRandomVehicleInfo_Prefix(ref Randomizer r, ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level, ref VehicleInfo __result)
        {
            if (dispatchDepth != 1 || !Manager.IsIndustryCargo(dispatchMaterial) || !Manager.IsRestrictedTarget(dispatchSource, dispatchTarget))
                return true;

            VehicleInfo small = Manager.GetSmallVehicle(ref r, service, subService, level, dispatchMaterial);
            if (small == null)
                return true;

            __result = small;
            return false;
        }

        // Reads the player's vehicle list of a building (null = "any vehicle"); set by Patcher, null without Vehicle Selector.
        internal static VehicleSelectorList GetVehicleSelectorList;

        internal delegate List<VehicleInfo> VehicleSelectorList(ushort buildingID, TransferManager.TransferReason material);

        // Vehicle Selector has picked a large truck from the player's list although a rule applies: take a small one from
        // the same list. A list with large trucks only is the player's decision and stays as it is.
        // Background: long lists copied to many buildings are common and made No Big Truck look broken.
        public static void VehicleSelector_ChooseVehicle_Postfix(ushort buildingID, ref VehicleInfo __result)
        {
            if (__result == null || !__result.m_isLargeVehicle || dispatchDepth != 1 || buildingID != dispatchSource || GetVehicleSelectorList == null)
                return;

            if (!Manager.IsIndustryCargo(dispatchMaterial) || !Manager.IsRestrictedTarget(dispatchSource, dispatchTarget))
                return;

            List<VehicleInfo> list = GetVehicleSelectorList(buildingID, dispatchMaterial);
            if (list == null)
                return;

            int small = 0;
            foreach (VehicleInfo info in list)
            {
                if (info != null && !info.m_isLargeVehicle)
                    small++;
            }

            if (small == 0)
                return;

            int index = SimulationManager.instance.m_randomizer.Int32((uint)small);
            foreach (VehicleInfo info in list)
            {
                if (info != null && !info.m_isLargeVehicle && index-- == 0)
                {
                    __result = info;
                    return;
                }
            }
        }

        // Finalizer: runs also if the original method throws, so the counter cannot get stuck.
        public static Exception DispatchFinalizer(Exception __exception)
        {
            if (dispatchDepth > 0)
                dispatchDepth--;
            return __exception;
        }

        // The game sorts vehicles with m_isLargeVehicle into the grid for ships and planes (m_vehicleGrid2). The collision
        // check of road vehicles only searches the normal grid, so trucks marked as "Large Vehicle" in Advanced Vehicle
        // Options were invisible to other vehicles and drove through each other. Ticking the box while such trucks were
        // on the road also made the game look for them in the wrong grid.
        // Replaces the field in the four places that choose the grid; all four must agree, see GridFixActive.
        public static IEnumerable<CodeInstruction> VehicleGrid_Transpiler(MethodBase original, IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(VehicleInfo), nameof(VehicleInfo.m_isLargeVehicle));
            var codes = new List<CodeInstruction>(instructions);
            var replaced = 0;
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldfld && Equals(code.operand, field))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(Patches), nameof(UsesLargeGrid));
                    replaced++;
                }
            }

            if (replaced != 1)
                throw new InvalidOperationException($"{original.DeclaringType}.{original.Name}: m_isLargeVehicle found {replaced} times, expected 1");

            return codes;
        }

        /// <summary>True once all four grid patches are applied; until then the game's own choice is used everywhere.</summary>
        public static bool GridFixActive;

        public static bool UsesLargeGrid(VehicleInfo info) =>
            info.m_isLargeVehicle && !(GridFixActive && info.m_vehicleType == VehicleInfo.VehicleType.Car);

        public static bool NBTCheckPrefix(ref bool __result)
        {
            __result = true;
            return false;
        }
    }
}
