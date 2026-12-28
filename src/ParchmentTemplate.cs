using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Builds the parchment item from the game's blank ocean chart and adds it to the native item directory, so the
    /// game saves, loads, sells and spawns it like any other item.
    /// </summary>
    internal static class ParchmentTemplate
    {
        public const int ItemIndex = 43100;
        private const int DonorIndex = 115; // "115 map ocean": the blank chart, unfolded mesh and wall attachment
        private const string DonorName = "115 map ocean";
        public const string ItemName = "sea chart";

        private static GameObject holder, template;

        public static void Register(PrefabsDirectory directory)
        {
            if (directory == null || directory.directory == null) return;
            var slots = directory.directory;
            if (slots.Length > ItemIndex && slots[ItemIndex] != null)
            {
                if (slots[ItemIndex] != template)
                    Plugin.Log.LogError("Item ID " + ItemIndex + " is used by " + slots[ItemIndex].name + ", so the sea chart was not added.");
                return;
            }
            if (!template)
            {
                var donor = slots.Length > DonorIndex ? slots[DonorIndex] : null;
                if (!donor || donor.name != DonorName || !donor.GetComponent<ShipItemFoldable>() || !donor.transform.Find("Quad"))
                {
                    Plugin.Log.LogError("The game's blank chart (item " + DonorIndex + ") was not found as expected, so the sea chart was not added.");
                    return;
                }
                template = Build(donor);
            }
            if (slots.Length <= ItemIndex)
            {
                var grown = new GameObject[ItemIndex + 1];
                Array.Copy(slots, grown, slots.Length);
                directory.directory = slots = grown;
            }
            slots[ItemIndex] = template;
        }

        private static GameObject Build(GameObject donor)
        {
            // Children of an inactive holder are not awake, so nothing native runs on the template itself.
            holder = new GameObject("Chartroom at Sea templates");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);
            var go = UnityEngine.Object.Instantiate(donor, holder.transform, false);
            go.name = ItemIndex + " " + ItemName;
            // The blank chart is scaled to 0.95. Crates reset an item to scale 1 when it is taken out, so mods that
            // pack starting gear (New Beginnings) only pack items at scale 1; at 1 the parchment goes in like any other.
            go.transform.localScale = Vector3.one;

            // SaveablePrefab requires a ShipItem, so the parchment's goes on before the foldable comes off.
            var foldable = go.GetComponent<ShipItemFoldable>();
            var item = go.AddComponent<ChartParchment>();
            Apply(item, Capture(foldable));
            item.foldedMesh = foldable.foldedMesh;
            item.unfoldedMesh = foldable.unfoldedMesh;
            item.foldedColliderSize = foldable.foldedColSize;
            var box = go.GetComponent<BoxCollider>();
            if (box)
            {
                item.unfoldedColliderSize = box.size;
                item.colliderCenter = box.center;
            }
            UnityEngine.Object.DestroyImmediate(foldable);
            if (go.GetComponents<ShipItem>().Length != 1)
                Plugin.Log.LogError("The sea chart still carries the blank chart's item component.");
            item.name = ItemName;
            item.sold = false;
            item.amount = 0f;
            // Match the game's scrolls (91 scroll): buoyancy >= mass so unattached charts float instead of sinking.
            item.mass = 0.1f;
            item.buoyancy = 1.25f;

            foreach (string child in new[] { "chart button", "chart texture" })
            {
                var found = go.transform.Find(child);
                if (found) UnityEngine.Object.DestroyImmediate(found.gameObject);
            }
            // The printed map's quad becomes the chart surface, a little wider but still clear of the torn edges.
            var quad = go.transform.Find("Quad");
            quad.name = ChartParchment.SurfaceName;
            quad.localScale = new Vector3(SurfaceWidth, SurfaceWidth * SheetLayout.Height / SheetLayout.NormalWidth, quad.localScale.z);

            var saveable = go.GetComponent<SaveablePrefab>();
            saveable.prefabIndex = ItemIndex;
            saveable.instanceId = 0;
            saveable.currentCrateId = 0;
            return go;
        }

        /// <summary>The surface's width in the item's own units. The native map quad is 0.784 wide.</summary>
        private const float SurfaceWidth = 0.82f;

        // The parchment keeps everything the blank chart's ShipItem was set up with.
        private static readonly Type[] CopiedTypes = { typeof(ShipItem), typeof(PickupableItem), typeof(GoPointerButton) };

        private static List<KeyValuePair<FieldInfo, object>> Capture(ShipItem source)
        {
            var values = new List<KeyValuePair<FieldInfo, object>>();
            foreach (var type in CopiedTypes)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    values.Add(new KeyValuePair<FieldInfo, object>(field, field.GetValue(source)));
            return values;
        }

        private static void Apply(ShipItem target, List<KeyValuePair<FieldInfo, object>> values)
        {
            foreach (var pair in values) pair.Key.SetValue(target, pair.Value);
        }
    }
}
