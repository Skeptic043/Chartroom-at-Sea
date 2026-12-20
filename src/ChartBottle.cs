using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// A clear bottle with a rolled chart inside, found among Message in a Bottle's shipwrecks. It is the game's
    /// wine bottle, so it floats as that does. Opening it (R while holding it) breaks it, as Message in a Bottle's
    /// bottles break, and puts the chart in your hand. The chart is chosen then, so a bottle left to sink costs nothing.
    /// </summary>
    internal sealed class ChartBottle : ShipItem
    {
        public const int ItemIndex = 43101;
        private const int DonorIndex = 59;
        private const string DonorName = "59 wine";
        public const string ItemName = "chart in a bottle";

        private bool opened, culled;

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            // The game culls an item by its own renderer only (AddLODGroup, a frame after OnLoad); the cork and roll go with it.
            if (!culled && GetComponent<LODGroup>() is LODGroup lod)
            {
                culled = true;
                var levels = lod.GetLODs();
                if (levels.Length > 0)
                {
                    levels[0].renderers = GetComponentsInChildren<Renderer>(true);
                    lod.SetLODs(levels);
                }
            }
            if (!sold) return;
            string text = held ? ItemName + "\nopen (R)" : ItemName;
            if (lookText != text) lookText = text;
        }

        public override void OnAltActivate(GoPointer pointer)
        {
            if (!sold || !held || opened || pointer == null) { base.OnAltActivate(pointer); return; }
            opened = true;
            Plugin.Instance.StartCoroutine(Open(pointer));
        }

        private IEnumerator Open(GoPointer pointer)
        {
            var found = FoundLoot.Next();
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            pointer.DropItem();
            DestroyItem();
            var chart = FoundLoot.SpawnChart(position, rotation, found, rolled: false);
            PlayBreakSound();
            NotificationUi.instance?.ShowNotification("You break the bottle\nand take out the chart");
            if (!chart) yield break;
            // The game sets a new item up at the end of its first frame (OnLoad); it is picked up after that.
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            if (chart && pointer && !pointer.GetHeldItem())
            {
                pointer.PickUpItem(chart);
                chart.IgnoreAltActivate(0.5f);
            }
        }

        private static AudioClip breakClip;
        private static AudioSource breakSource;
        private static bool breakClipLoaded;

        private static void PlayBreakSound()
        {
            if (!breakClipLoaded)
            {
                breakClipLoaded = true;
                breakClip = LoadWav("sound/bottle-break.wav");
            }
            if (!breakClip) return;
            if (!breakSource)
            {
                var go = new GameObject("Chartroom at Sea bottle audio") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(go);
                breakSource = go.AddComponent<AudioSource>();
                breakSource.spatialBlend = 0f;
            }
            breakSource.pitch = Random.Range(0.95f, 1.05f);
            breakSource.PlayOneShot(breakClip, 0.7f);
        }

        private static AudioClip LoadWav(string resourceName)
        {
            try
            {
                using (var stream = typeof(ChartBottle).Assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        Plugin.Log.LogWarning("Bottle break sound resource was not found: " + resourceName);
                        return null;
                    }
                    using (var reader = new BinaryReader(stream))
                    {
                        if (new string(reader.ReadChars(4)) != "RIFF") return null;
                        reader.ReadInt32();
                        if (new string(reader.ReadChars(4)) != "WAVE") return null;
                        int channels = 0, sampleRate = 0, bitsPerSample = 0;
                        byte[] pcm = null;
                        while (stream.Position + 8 <= stream.Length)
                        {
                            string chunkId = new string(reader.ReadChars(4));
                            int chunkSize = reader.ReadInt32();
                            long next = stream.Position + chunkSize + (chunkSize & 1);
                            if (chunkId == "fmt " && chunkSize >= 16)
                            {
                                int format = reader.ReadInt16();
                                channels = reader.ReadInt16();
                                sampleRate = reader.ReadInt32();
                                reader.ReadInt32(); // byte rate
                                reader.ReadInt16(); // block align
                                bitsPerSample = reader.ReadInt16();
                                if (format != 1 || bitsPerSample != 16) return null;
                            }
                            else if (chunkId == "data" && chunkSize > 0)
                            {
                                pcm = reader.ReadBytes(chunkSize);
                            }
                            stream.Position = next;
                        }
                        if (pcm == null || channels <= 0 || sampleRate <= 0) return null;
                        int sampleCount = pcm.Length / 2;
                        var samples = new float[sampleCount];
                        for (int i = 0; i < sampleCount; i++)
                            samples[i] = System.BitConverter.ToInt16(pcm, i * 2) / 32768f;
                        var clip = AudioClip.Create("bottle-break", sampleCount / channels, channels, sampleRate, false);
                        clip.SetData(samples, 0);
                        return clip;
                    }
                }
            }
            catch (System.Exception error)
            {
                Plugin.Log.LogWarning("Bottle break sound could not be loaded: " + error.Message);
                return null;
            }
        }

        /// <summary>For Message in a Bottle's wrecks: a sold bottle on the water, saved with the game.</summary>
        public static ShipItem Spawn(Vector3 position, Quaternion rotation)
        {
            var template = FoundLoot.Template(ItemIndex);
            if (!template) return null;
            var go = Instantiate(template, position, rotation);
            var item = go.GetComponent<ChartBottle>();
            item.sold = true;
            go.GetComponent<SaveablePrefab>().RegisterToSave();
            return item;
        }

        private static GameObject holder, template;

        /// <summary>Adds the bottle to the native item directory beside the sea chart.</summary>
        public static void Register(PrefabsDirectory directory)
        {
            if (directory == null || directory.directory == null) return;
            var slots = directory.directory;
            if (slots.Length > ItemIndex && slots[ItemIndex] != null)
            {
                if (slots[ItemIndex] != template)
                    Plugin.Log.LogError("Item ID " + ItemIndex + " is used by " + slots[ItemIndex].name + ", so the chart in a bottle was not added.");
                return;
            }
            if (!template)
            {
                var donor = slots.Length > DonorIndex ? slots[DonorIndex] : null;
                var chart = slots.Length > ParchmentTemplate.ItemIndex ? slots[ParchmentTemplate.ItemIndex] : null;
                if (!donor || donor.name != DonorName || !donor.GetComponent<ShipItemBottle>() || !donor.GetComponent<MeshRenderer>())
                {
                    Plugin.Log.LogError("The game's wine bottle (item " + DonorIndex + ") was not found as expected, so the chart in a bottle was not added.");
                    return;
                }
                if (!chart)
                {
                    Plugin.Log.LogError("The sea chart was not added, so the chart in a bottle was not either.");
                    return;
                }
                template = Build(donor, chart.GetComponent<ChartParchment>());
            }
            if (slots.Length <= ItemIndex)
            {
                var grown = new GameObject[ItemIndex + 1];
                System.Array.Copy(slots, grown, slots.Length);
                directory.directory = slots = grown;
            }
            slots[ItemIndex] = template;
        }

        private static GameObject Build(GameObject donor, ChartParchment chart)
        {
            holder = new GameObject("Chartroom at Sea bottle template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            var go = Instantiate(donor, holder.transform, false);
            go.name = ItemIndex + " " + ItemName;

            // The bottle keeps everything the wine bottle's item was set up with, floating included, but holds no wine.
            var bottle = go.GetComponent<ShipItemBottle>();
            var item = go.AddComponent<ChartBottle>();
            foreach (var type in new[] { typeof(ShipItem), typeof(PickupableItem), typeof(GoPointerButton) })
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    field.SetValue(item, field.GetValue(bottle));
            DestroyImmediate(bottle);
            var good = go.GetComponent<Good>();
            if (good) DestroyImmediate(good);
            item.name = ItemName;
            item.sold = false;
            item.amount = 0f;
            item.health = 0f;
            item.value = 5;

            var renderer = go.GetComponent<MeshRenderer>();
            var painted = renderer.sharedMaterial;
            renderer.sharedMaterial = Glass(painted);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The game's rolled chart at 0.47 of its size, standing on the bottom of the bottle and leaning across
            // it to rest against the far wall. Fitted to the game's meshes: the wine bottle's body is 0.149 across
            // and its bottom is at y -0.228; the roll is 0.8 long and 0.084 deep. It reaches y 0.143, below the shoulder.
            var roll = new GameObject("chart roll") { layer = go.layer };
            roll.transform.SetParent(go.transform, false);
            var rollMesh = chart.foldedMesh;
            roll.transform.localRotation = Quaternion.Euler(17f, 0f, 0f);
            roll.transform.localScale = Vector3.one * 0.47f;
            roll.transform.localPosition = new Vector3(0.0024f, -0.0458f, 0.0112f);
            roll.AddComponent<MeshFilter>().sharedMesh = rollMesh;
            roll.AddComponent<MeshRenderer>().sharedMaterial = chart.GetComponent<MeshRenderer>().sharedMaterial;

            // A cork in the neck, whose top is at y 0.301, standing a little proud of it.
            var cork = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(cork.GetComponent<Collider>());
            cork.name = "cork";
            cork.layer = go.layer;
            cork.transform.SetParent(go.transform, false);
            cork.transform.localPosition = new Vector3(0f, 0.300f, 0f);
            cork.transform.localScale = new Vector3(0.052f, 0.022f, 0.052f);
            var corkMaterial = new Material(painted) { mainTexture = null, color = new Color(0.52f, 0.38f, 0.24f) };
            corkMaterial.SetFloat("_Glossiness", 0.1f);
            cork.GetComponent<MeshRenderer>().sharedMaterial = corkMaterial;

            var saveable = go.GetComponent<SaveablePrefab>();
            saveable.prefabIndex = ItemIndex;
            saveable.instanceId = 0;
            saveable.currentCrateId = 0;
            return go;
        }

        /// <summary>
        /// Clear, faintly green glass with the same dull finish as the game's own painted bottles (their material's
        /// gloss is kept). Blended as the chart ink is (premultiplied, the variant the game ships), so the colour is
        /// scaled by its opacity.
        /// </summary>
        private static Material Glass(Material painted)
        {
            const float opacity = 0.28f;
            var result = new Material(painted) { mainTexture = null, color = new Color(0.80f * opacity, 0.92f * opacity, 0.85f * opacity, opacity) };
            result.SetFloat("_Mode", 2f);
            result.SetFloat("_Metallic", 0f);
            result.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            result.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            result.SetInt("_ZWrite", 0);
            result.DisableKeyword("_ALPHATEST_ON");
            result.EnableKeyword("_ALPHABLEND_ON");
            result.SetOverrideTag("RenderType", "Transparent");
            result.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return result;
        }
    }
}
