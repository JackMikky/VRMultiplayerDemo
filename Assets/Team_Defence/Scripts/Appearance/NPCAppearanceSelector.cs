using System;
using System.Collections.Generic;

namespace TeamDefence.Appearance
{
    /// <summary>
    /// Pure C# deterministic appearance selector.
    /// Uses a seeded System.Random with WeightedRandomSelector so identical seeds produce identical looks
    /// across clients (ready for future v1.3.0 NGO network sync).
    /// </summary>
    public static class NPCAppearanceSelector
    {
        private readonly struct IndexedPool
        {
            public readonly int Index;
            public readonly AppearanceVariantPool Pool;

            public IndexedPool(int index, AppearanceVariantPool pool)
            {
                Index = index;
                Pool = pool;
            }
        }

        /// <summary>
        /// Selects a complete body, material index, and attachment combination from candidate pools using the given seed.
        /// </summary>
        public static AppearanceSelectionResult SelectAppearance(IReadOnlyList<AppearanceVariantPool> pools, int seed)
        {
            var result = new AppearanceSelectionResult();
            if (pools == null || pools.Count == 0)
            {
                return result;
            }

            // Filter out empty pools so selection never picks a group with no usable bodies.
            List<IndexedPool> validPools = CollectValidPools(pools);
            if (validPools.Count == 0)
            {
                return result;
            }

            var rng = new Random(seed);
            Func<float, float> rollSelector = total => (float)(rng.NextDouble() * total);
            Func<int, int> fallbackSelector = count => rng.Next(count);

            // 1. Choose visual pack pool (e.g. PolygonCity or PolygonGeneric).
            IndexedPool chosenPool = WeightedRandomSelector.Select(
                validPools,
                item => item.Pool.poolWeight,
                rollSelector,
                fallbackSelector);

            result.SelectedPoolIndex = chosenPool.Index;

            // 2. Choose an allowed body mesh and record its gender.
            List<AppearanceBodyEntry> validBodies = CollectValidBodies(chosenPool.Pool.bodies);
            AppearanceBodyEntry chosenBody = WeightedRandomSelector.Select(
                validBodies,
                b => b.weight,
                rollSelector,
                fallbackSelector);

            if (chosenBody != null)
            {
                result.SelectedBodyName = chosenBody.partName;
                result.SelectedGender = chosenBody.gender;
            }

            // 3. Choose a material variant index belonging to the selected pool.
            int matCount = chosenPool.Pool.EffectiveMaterialCount;
            if (matCount > 0)
            {
                result.SelectedMaterialIndex = rng.Next(matCount);
            }

            // 4. Select compatible attachments by slot priority, gender, and hair-clipping rules.
            SelectAttachments(chosenPool.Pool, result.SelectedGender, rng, rollSelector, fallbackSelector, result.EnabledAttachmentNames);
            return result;
        }

        private static List<IndexedPool> CollectValidPools(IReadOnlyList<AppearanceVariantPool> pools)
        {
            var validPools = new List<IndexedPool>(pools.Count);
            for (int i = 0; i < pools.Count; i++)
            {
                AppearanceVariantPool pool = pools[i];
                if (pool != null && HasValidBody(pool.bodies))
                {
                    validPools.Add(new IndexedPool(i, pool));
                }
            }
            return validPools;
        }

        private static bool HasValidBody(List<AppearanceBodyEntry> bodies)
        {
            if (bodies == null) return false;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] != null && !string.IsNullOrEmpty(bodies[i].partName))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<AppearanceBodyEntry> CollectValidBodies(List<AppearanceBodyEntry> bodies)
        {
            var valid = new List<AppearanceBodyEntry>(bodies.Count);
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] != null && !string.IsNullOrEmpty(bodies[i].partName))
                {
                    valid.Add(bodies[i]);
                }
            }
            return valid;
        }

        private static void SelectAttachments(
            AppearanceVariantPool pool,
            NPCGender bodyGender,
            Random rng,
            Func<float, float> rollSelector,
            Func<int, int> fallbackSelector,
            List<string> enabledAttachments)
        {
            if (pool.attachments == null || pool.attachments.Count == 0)
            {
                return;
            }

            // Evaluate Headwear first so hats/hoods with hidesHair=true suppress the Hair slot.
            AppearanceAttachmentEntry headwear = TryPickSlotAttachment(
                pool.attachments, AppearanceAttachmentSlot.Headwear, bodyGender, pool.headwearChance, rng, rollSelector, fallbackSelector);

            bool hideHair = false;
            if (headwear != null)
            {
                enabledAttachments.Add(headwear.partName);
                hideHair = headwear.hidesHair;
            }

            if (!hideHair)
            {
                AppearanceAttachmentEntry hair = TryPickSlotAttachment(
                    pool.attachments, AppearanceAttachmentSlot.Hair, bodyGender, pool.hairChance, rng, rollSelector, fallbackSelector);
                if (hair != null)
                {
                    enabledAttachments.Add(hair.partName);
                }
            }

            AppearanceAttachmentEntry facewear = TryPickSlotAttachment(
                pool.attachments, AppearanceAttachmentSlot.Facewear, bodyGender, pool.facewearChance, rng, rollSelector, fallbackSelector);
            if (facewear != null)
            {
                enabledAttachments.Add(facewear.partName);
            }

            // Only Male or unspecified-gender bodies may roll facial hair.
            if (bodyGender == NPCGender.Male || bodyGender == NPCGender.Any)
            {
                AppearanceAttachmentEntry facialHair = TryPickSlotAttachment(
                    pool.attachments, AppearanceAttachmentSlot.FacialHair, bodyGender, pool.facialHairChance, rng, rollSelector, fallbackSelector);
                if (facialHair != null)
                {
                    enabledAttachments.Add(facialHair.partName);
                }
            }
        }

        private static AppearanceAttachmentEntry TryPickSlotAttachment(
            List<AppearanceAttachmentEntry> allAttachments,
            AppearanceAttachmentSlot slot,
            NPCGender bodyGender,
            float chance,
            Random rng,
            Func<float, float> rollSelector,
            Func<int, int> fallbackSelector)
        {
            if (chance <= 0f)
            {
                return null;
            }

            double roll = rng.NextDouble();
            if (roll > chance)
            {
                return null;
            }

            var candidates = new List<AppearanceAttachmentEntry>();
            for (int i = 0; i < allAttachments.Count; i++)
            {
                AppearanceAttachmentEntry entry = allAttachments[i];
                if (entry == null || string.IsNullOrEmpty(entry.partName) || entry.slot != slot)
                {
                    continue;
                }

                if (IsGenderCompatible(entry.allowedGender, bodyGender))
                {
                    candidates.Add(entry);
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            return WeightedRandomSelector.Select(candidates, e => e.weight, rollSelector, fallbackSelector);
        }

        private static bool IsGenderCompatible(NPCGender allowedGender, NPCGender bodyGender)
        {
            if (allowedGender == NPCGender.Any)
            {
                return true;
            }

            // Treat unspecified body gender as Male-compatible to avoid dropping default accessories.
            if (bodyGender == NPCGender.Any)
            {
                return allowedGender == NPCGender.Male;
            }

            return allowedGender == bodyGender;
        }
    }
}