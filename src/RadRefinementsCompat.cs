using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Optional soft-dependency integration with RadRefinements' quick map hotkey (ViewMap).
    /// Adds "sea chart" to ViewMap.MapNames and intercepts ViewMap.ToggleMap only when a ChartParchment is involved,
    /// avoiding RadRefinements' ShipItemFoldable NullReferenceException and empty-hand early return.
    /// </summary>
    internal static class RadRefinementsCompat
    {
        public const string PluginId = "com.raddude.radrefinements";

        private static FieldInfo mapSlotIndexField;
        private static FieldInfo mapNamesField;
        private static PropertyInfo swapEnabledValueProp;
        private static object swapEnabledEntry;
        private static PropertyInfo quickMapEnabledValueProp;
        private static object quickMapEnabledEntry;
        private static PropertyInfo quickMapKeyValueProp;
        private static object quickMapKeyEntry;
        private static int lastSlotIndex = -1;

        public static void Install(Harmony harmony)
        {
            var viewMapType = AccessTools.TypeByName("RadRefinements.ViewMap");
            if (viewMapType == null) return;

            mapNamesField = AccessTools.Field(viewMapType, "MapNames");
            if (mapNamesField != null && mapNamesField.IsStatic && mapNamesField.FieldType == typeof(string[]))
            {
                var names = mapNamesField.GetValue(null) as string[];
                if (names != null && !names.Contains(ParchmentTemplate.ItemName))
                {
                    var grown = new string[names.Length + 1];
                    Array.Copy(names, grown, names.Length);
                    grown[names.Length] = ParchmentTemplate.ItemName;
                    mapNamesField.SetValue(null, grown);
                }
            }
            else
            {
                Plugin.Log.LogWarning("RadRefinements.ViewMap.MapNames was not found as expected; sea charts were not added to its quick map list.");
                return;
            }

            mapSlotIndexField = AccessTools.Field(viewMapType, "_mapSlotIndex");
            var configsType = AccessTools.TypeByName("RadRefinements.Configs");
            var swapField = configsType != null ? AccessTools.Field(configsType, "enableInventorySwap") : null;
            if (swapField != null && swapField.IsStatic)
            {
                swapEnabledEntry = swapField.GetValue(null);
                swapEnabledValueProp = swapEnabledEntry?.GetType().GetProperty("Value");
            }
            var quickEnabledField = configsType != null ? AccessTools.Field(configsType, "enableQuickMap") : null;
            if (quickEnabledField != null && quickEnabledField.IsStatic)
            {
                quickMapEnabledEntry = quickEnabledField.GetValue(null);
                quickMapEnabledValueProp = quickMapEnabledEntry?.GetType().GetProperty("Value");
            }
            var quickKeyField = configsType != null ? AccessTools.Field(configsType, "quickMapKey") : null;
            if (quickKeyField != null && quickKeyField.IsStatic)
            {
                quickMapKeyEntry = quickKeyField.GetValue(null);
                quickMapKeyValueProp = quickMapKeyEntry?.GetType().GetProperty("Value");
            }
            var toggleMethod = AccessTools.Method(viewMapType, "ToggleMap");
            if (toggleMethod == null)
            {
                Plugin.Log.LogWarning("RadRefinements.ViewMap.ToggleMap was not found; sea charts may error with RadRefinements' quick map key.");
                return;
            }

            harmony.Patch(toggleMethod, prefix: new HarmonyMethod(AccessTools.Method(typeof(RadRefinementsCompat), nameof(ToggleMapPrefix))));
            Plugin.Log.LogInfo("RadRefinements detected: sea charts now work with its quick map key.");
        }

        /// <summary>
        /// RadRefinements polls its quick map key from LookUI.LateUpdate, which ChartMode hides while a chart is open.
        /// Poll the same configured key here so pressing it closes and stows a held open chart cleanly.
        /// </summary>
        public static void UpdateWhileOpen()
        {
            if (quickMapEnabledEntry == null || quickMapEnabledValueProp == null || quickMapKeyEntry == null || quickMapKeyValueProp == null)
                return;
            if (ChartMode.Current == null || Time.timeScale <= 0f || GameState.wasInSettingsMenu) return;
            if (!(quickMapEnabledValueProp.GetValue(quickMapEnabledEntry, null) is bool enabled) || !enabled) return;
            if (!(quickMapKeyValueProp.GetValue(quickMapKeyEntry, null) is KeyCode key) || key == KeyCode.None) return;
            if (!Input.GetKeyDown(key)) return;
            ToggleMapPrefix();
        }

        private static bool ToggleMapPrefix()
        {
            try
            {
                var pointer = UnityEngine.Object.FindObjectOfType<InventoryHotkeys>()?.GetComponent<GoPointer>();
                if (!pointer) return true;

                if (ChartMode.Current != null)
                {
                    // Never let RadRefinements' quick map key fire while typing, in file dialogs, or on a table/wall chart.
                    if (ChartMode.JustOpened || ChartMode.Ui?.FocusedField != null || ChartMode.Ui?.FileMode != null)
                        return false;
                    if (!QuickMap.IsHeldOpenChart(pointer)) return false;

                    if (ChartMode.Current is ChartParchment openParchment)
                    {
                        ChartMode.Close();
                        StowParchment(pointer, openParchment);
                        return false;
                    }
                    ChartMode.Close();
                    return true;
                }

                var held = pointer.GetHeldItem();
                if (held is ChartParchment heldParchment)
                {
                    StowParchment(pointer, heldParchment);
                    return false;
                }

                // Only handle withdrawing when the leftmost eligible map in inventory is one of our sea charts.
                var mapSlot = FindLeftmostMapSlot();
                if (!mapSlot || !(mapSlot.currentItem is ChartParchment chart)) return true;

                if (!held)
                {
                    RememberSlot(mapSlot.slotIndex);
                    mapSlot.OnActivate(pointer);
                    chart.UnrollIfNeeded();
                    return false;
                }

                if (!CanEnterInventory(held) || !IsInventorySwapEnabled()) return false;
                var heldShip = held.GetComponent<ShipItem>();
                RememberSlot(mapSlot.slotIndex);
                mapSlot.WithdrawItem();
                held.OnDrop();
                pointer.DropItem();
                mapSlot.InsertItem(heldShip);
                pointer.PickUpItem(chart);
                chart.UnrollIfNeeded();
                return false;
            }
            catch (Exception error)
            {
                Plugin.Log.LogError(error);
                return true;
            }
        }

        private static void StowParchment(GoPointer pointer, ChartParchment parchment)
        {
            var slots = GPButtonInventorySlot.inventorySlots;
            if (slots == null || !CanEnterInventory(parchment)) return;

            int preferred = ReadRememberedSlot();
            GPButtonInventorySlot target = null;
            if (preferred >= 0 && preferred < slots.Length && slots[preferred] && !slots[preferred].currentItem)
                target = slots[preferred];
            if (!target)
                foreach (var candidate in slots)
                    if (candidate && !candidate.currentItem) { target = candidate; break; }
            if (!target) return;

            parchment.OnDrop();
            pointer.DropItem();
            target.InsertItem(parchment);
        }

        private static GPButtonInventorySlot FindLeftmostMapSlot()
        {
            var slots = GPButtonInventorySlot.inventorySlots;
            if (slots == null) return null;
            var names = mapNamesField != null ? mapNamesField.GetValue(null) as string[] : null;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (!slot || !slot.currentItem) continue;
                if (slot.currentItem is ChartParchment) return slot;
                if (names != null && names.Contains(slot.currentItem.name)) return slot;
            }
            return null;
        }

        private static bool IsInventorySwapEnabled() =>
            swapEnabledEntry == null || swapEnabledValueProp == null || !(swapEnabledValueProp.GetValue(swapEnabledEntry, null) is bool enabled) || enabled;

        private static void RememberSlot(int index)
        {
            lastSlotIndex = index;
            if (mapSlotIndexField != null && mapSlotIndexField.IsStatic)
                mapSlotIndexField.SetValue(null, index);
        }

        private static int ReadRememberedSlot()
        {
            if (lastSlotIndex >= 0) return lastSlotIndex;
            if (mapSlotIndexField != null && mapSlotIndexField.IsStatic && mapSlotIndexField.GetValue(null) is int idx)
                return idx;
            return -1;
        }

        private static bool CanEnterInventory(PickupableItem held)
        {
            if (!held) return false;
            var ship = held.GetComponent<ShipItem>();
            if (!ship || !ship.sold || ship.big) return false;
            var bottle = held.GetComponent<ShipItemBottle>();
            if (bottle && bottle.GetCapacity() > 10f) return false;
            return true;
        }
    }
}
