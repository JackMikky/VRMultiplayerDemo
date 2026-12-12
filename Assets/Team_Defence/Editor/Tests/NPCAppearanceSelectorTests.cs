using System.Collections.Generic;
using NUnit.Framework;
using TeamDefence.Appearance;

public class NPCAppearanceSelectorTests
{
    private static AppearanceVariantPool CreateGenericCivilianPool()
    {
        return new AppearanceVariantPool
        {
            poolName = "PolygonGeneric",
            poolWeight = 1f,
            materialVariantCount = 12,
            hairChance = 1f,
            headwearChance = 0f,
            facewearChance = 0f,
            facialHairChance = 1f,
            bodies = new List<AppearanceBodyEntry>
            {
                new AppearanceBodyEntry { partName = "SM_Gen_Chr_Street_Male_01", gender = NPCGender.Male, weight = 1f },
                new AppearanceBodyEntry { partName = "SM_Gen_Chr_Street_Female_01", gender = NPCGender.Female, weight = 1f }
            },
            attachments = new List<AppearanceAttachmentEntry>
            {
                new AppearanceAttachmentEntry { partName = "SM_Gen_Chr_Attach_Hair_04", slot = AppearanceAttachmentSlot.Hair, allowedGender = NPCGender.Any },
                new AppearanceAttachmentEntry { partName = "SM_Gen_Chr_Attach_Hair_05", slot = AppearanceAttachmentSlot.Hair, allowedGender = NPCGender.Any },
                new AppearanceAttachmentEntry { partName = "SM_Gen_Chr_Attach_Hat_01", slot = AppearanceAttachmentSlot.Headwear, allowedGender = NPCGender.Any, hidesHair = true },
                new AppearanceAttachmentEntry { partName = "SM_Gen_Chr_Attach_Sunglasses_01", slot = AppearanceAttachmentSlot.Facewear, allowedGender = NPCGender.Any },
                new AppearanceAttachmentEntry { partName = "SM_Gen_Chr_Attach_Beard_01", slot = AppearanceAttachmentSlot.FacialHair, allowedGender = NPCGender.Male }
            }
        };
    }

    [Test]
    public void SelectAppearance_WithSameSeed_ProducesIdenticalResult()
    {
        var pools = new List<AppearanceVariantPool>
        {
            CreateGenericCivilianPool(),
            new AppearanceVariantPool
            {
                poolName = "PolygonCity",
                poolWeight = 1f,
                materialVariantCount = 12,
                bodies = new List<AppearanceBodyEntry>
                {
                    new AppearanceBodyEntry { partName = "Character_Male_Jacket", gender = NPCGender.Male }
                }
            }
        };

        var first = NPCAppearanceSelector.SelectAppearance(pools, 12345);
        var second = NPCAppearanceSelector.SelectAppearance(pools, 12345);

        Assert.AreEqual(first.SelectedPoolIndex, second.SelectedPoolIndex);
        Assert.AreEqual(first.SelectedBodyName, second.SelectedBodyName);
        Assert.AreEqual(first.SelectedMaterialIndex, second.SelectedMaterialIndex);
        CollectionAssert.AreEqual(first.EnabledAttachmentNames, second.EnabledAttachmentNames);
    }

    [Test]
    public void SelectAppearance_OnlySelectsFromAllowedBodiesWhitelist()
    {
        var pool = CreateGenericCivilianPool();
        var allowed = new HashSet<string> { "SM_Gen_Chr_Street_Male_01", "SM_Gen_Chr_Street_Female_01" };

        for (int seed = 0; seed < 50; seed++)
        {
            var result = NPCAppearanceSelector.SelectAppearance(new[] { pool }, seed);
            Assert.IsTrue(allowed.Contains(result.SelectedBodyName));
            Assert.That(result.SelectedMaterialIndex, Is.InRange(0, 11));
        }
    }

    [Test]
    public void SelectAppearance_FemaleBodyNeverGetsMaleOnlyFacialHair()
    {
        var pool = CreateGenericCivilianPool();
        pool.bodies = new List<AppearanceBodyEntry>
        {
            new AppearanceBodyEntry { partName = "SM_Gen_Chr_Street_Female_01", gender = NPCGender.Female }
        };
        pool.facialHairChance = 1f;

        for (int seed = 0; seed < 20; seed++)
        {
            var result = NPCAppearanceSelector.SelectAppearance(new[] { pool }, seed);
            Assert.IsFalse(result.EnabledAttachmentNames.Contains("SM_Gen_Chr_Attach_Beard_01"));
        }
    }

    [Test]
    public void SelectAppearance_HeadwearWithHidesHair_SuppressesHairAttachment()
    {
        var pool = CreateGenericCivilianPool();
        pool.hairChance = 1f;
        pool.headwearChance = 1f;
        pool.facialHairChance = 0f;

        for (int seed = 0; seed < 20; seed++)
        {
            var result = NPCAppearanceSelector.SelectAppearance(new[] { pool }, seed);
            Assert.IsTrue(result.EnabledAttachmentNames.Contains("SM_Gen_Chr_Attach_Hat_01"));
            Assert.IsFalse(result.EnabledAttachmentNames.Contains("SM_Gen_Chr_Attach_Hair_04"));
            Assert.IsFalse(result.EnabledAttachmentNames.Contains("SM_Gen_Chr_Attach_Hair_05"));
        }
    }

    [Test]
    public void SelectAppearance_SkipsEmptyPools_AndHandlesNullOrEmptyListGracefully()
    {
        var emptyResult = NPCAppearanceSelector.SelectAppearance(new List<AppearanceVariantPool>(), 1);
        Assert.AreEqual(-1, emptyResult.SelectedPoolIndex);
        Assert.IsNull(emptyResult.SelectedBodyName);

        var emptyPool = new AppearanceVariantPool { poolName = "Empty", poolWeight = 10f };
        var validPool = CreateGenericCivilianPool();
        var result = NPCAppearanceSelector.SelectAppearance(new[] { emptyPool, validPool }, 42);

        Assert.AreEqual(1, result.SelectedPoolIndex);
        Assert.IsNotNull(result.SelectedBodyName);
    }

    [Test]
    public void Randomizer_ApplyAppearance_SwitchesVisualGroupAndSyncsHoldPoint()
    {
        var profile = UnityEngine.ScriptableObject.CreateInstance<NPCAppearanceProfile>();
        profile.Pools.Add(new AppearanceVariantPool
        {
            poolName = "City",
            poolWeight = 1f,
            bodies = new List<AppearanceBodyEntry>
            {
                new AppearanceBodyEntry { partName = "Character_Male_Jacket", gender = NPCGender.Male }
            }
        });
        profile.Pools.Add(new AppearanceVariantPool
        {
            poolName = "Generic",
            poolWeight = 1f,
            bodies = new List<AppearanceBodyEntry>
            {
                new AppearanceBodyEntry { partName = "SM_Gen_Chr_Street_Male_01", gender = NPCGender.Male }
            }
        });

        var npcRoot = new UnityEngine.GameObject("TestNPC");
        var cityRoot = new UnityEngine.GameObject("Visual_City");
        cityRoot.transform.SetParent(npcRoot.transform, false);
        var cityHand = new UnityEngine.GameObject("Hand_R");
        cityHand.transform.SetParent(cityRoot.transform, false);
        var cityBody = new UnityEngine.GameObject("Character_Male_Jacket");
        cityBody.transform.SetParent(cityRoot.transform, false);
        var citySmr = cityBody.AddComponent<UnityEngine.SkinnedMeshRenderer>();
        cityBody.AddComponent<AppearancePartTag>().Configure("Character_Male_Jacket", AppearancePartKind.Body, citySmr);

        var genRoot = new UnityEngine.GameObject("Visual_Generic");
        genRoot.transform.SetParent(npcRoot.transform, false);
        var genHand = new UnityEngine.GameObject("Hand_R");
        genHand.transform.SetParent(genRoot.transform, false);
        var genBody = new UnityEngine.GameObject("SM_Gen_Chr_Street_Male_01");
        genBody.transform.SetParent(genRoot.transform, false);
        var genSmr = genBody.AddComponent<UnityEngine.SkinnedMeshRenderer>();
        genBody.AddComponent<AppearancePartTag>().Configure("SM_Gen_Chr_Street_Male_01", AppearancePartKind.Body, genSmr);

        var holdPoint = new UnityEngine.GameObject("HoldPoint").transform;
        holdPoint.SetParent(cityHand.transform, false);
        holdPoint.localPosition = new UnityEngine.Vector3(0.1f, 0.2f, 0.3f);

        var randomizer = npcRoot.AddComponent<NPCAppearanceRandomizer>();
        randomizer.Configure(
            profile,
            new List<NPCAppearanceRandomizer.VisualGroupBinding>
            {
                new NPCAppearanceRandomizer.VisualGroupBinding { poolName = "City", visualRoot = cityRoot },
                new NPCAppearanceRandomizer.VisualGroupBinding { poolName = "Generic", visualRoot = genRoot }
            },
            holdPoint,
            preserveHoldTransform: true);

        try
        {
            var result = randomizer.ApplyAppearance(123);
            Assert.IsNotNull(result);
            UnityEngine.Transform expectedHand = result.SelectedPoolIndex == 0 ? cityHand.transform : genHand.transform;
            Assert.AreSame(expectedHand, holdPoint.parent);
            Assert.AreEqual(new UnityEngine.Vector3(0.1f, 0.2f, 0.3f), holdPoint.localPosition);
            Assert.IsTrue(result.SelectedPoolIndex == 0 ? cityRoot.activeSelf : genRoot.activeSelf);
            Assert.IsFalse(result.SelectedPoolIndex == 0 ? genRoot.activeSelf : cityRoot.activeSelf);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(npcRoot);
            UnityEngine.Object.DestroyImmediate(profile);
        }
    }

    [Test]
    public void Randomizer_ApplyAppearance_MatchesByPartTagIdEvenWhenGameObjectRenamed()
    {
        var profile = UnityEngine.ScriptableObject.CreateInstance<NPCAppearanceProfile>();
        profile.Pools.Add(new AppearanceVariantPool
        {
            poolName = "CustomPack",
            poolWeight = 1f,
            headwearChance = 1f,
            bodies = new List<AppearanceBodyEntry>
            {
                new AppearanceBodyEntry { partName = "Hero_Body_A", gender = NPCGender.Male }
            },
            attachments = new List<AppearanceAttachmentEntry>
            {
                new AppearanceAttachmentEntry { partName = "Hero_Hat_01", slot = AppearanceAttachmentSlot.Headwear, allowedGender = NPCGender.Any }
            }
        });

        var npcRoot = new UnityEngine.GameObject("TestNPC_Custom");
        var rigRoot = new UnityEngine.GameObject("Visual_Custom");
        rigRoot.transform.SetParent(npcRoot.transform, false);

        var selectedBody = new UnityEngine.GameObject("Renamed_Body_Mesh_01");
        selectedBody.transform.SetParent(rigRoot.transform, false);
        var selectedBodyRenderer = selectedBody.AddComponent<UnityEngine.SkinnedMeshRenderer>();
        selectedBody.AddComponent<AppearancePartTag>().Configure("Hero_Body_A", AppearancePartKind.Body, selectedBodyRenderer);

        var excludedBody = new UnityEngine.GameObject("Arbitrary_Unlisted_Body");
        excludedBody.transform.SetParent(rigRoot.transform, false);
        var excludedBodyRenderer = excludedBody.AddComponent<UnityEngine.SkinnedMeshRenderer>();
        excludedBody.AddComponent<AppearancePartTag>().Configure("Hero_Body_Excluded", AppearancePartKind.Body, excludedBodyRenderer);

        var renamedHat = new UnityEngine.GameObject("Fancy_Hat_Renamed");
        renamedHat.transform.SetParent(rigRoot.transform, false);
        var hatRenderer = renamedHat.AddComponent<UnityEngine.MeshRenderer>();
        renamedHat.AddComponent<AppearancePartTag>().Configure("Hero_Hat_01", AppearancePartKind.Attachment, hatRenderer);

        var randomizer = npcRoot.AddComponent<NPCAppearanceRandomizer>();
        randomizer.Configure(
            profile,
            new List<NPCAppearanceRandomizer.VisualGroupBinding>
            {
                new NPCAppearanceRandomizer.VisualGroupBinding { poolName = "CustomPack", visualRoot = rigRoot }
            });

        try
        {
            var result = randomizer.ApplyAppearance(7);
            Assert.IsNotNull(result);
            Assert.AreEqual("Hero_Body_A", result.SelectedBodyName);
            Assert.IsTrue(selectedBody.activeSelf);
            Assert.IsFalse(excludedBody.activeSelf);
            Assert.IsTrue(renamedHat.activeSelf);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(npcRoot);
            UnityEngine.Object.DestroyImmediate(profile);
        }
    }
}
