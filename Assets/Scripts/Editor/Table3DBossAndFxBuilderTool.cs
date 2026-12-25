#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 階段 6（步驟 21-B ＋ 1 HP 瀕死心跳演出）整合建置工具：
    /// 選單：Tools -> Holdem 3D -> 5. Setup Boss Ink Presence & 1HP FX
    /// - 嚴格僅對 Assets/Scenes/SampleScene_3D.unity 執行（絕不碰 SampleScene.unity）。
    /// - 效能硬性規範：新增即時 Light 數量 = 0；所有發光皆採 HDR Emission ＋ MaterialPropertyBlock 與輕量粒子。
    /// 1. 於對面座位陰影處建立 BossInkPresence3D（濃黑兜帽肩影、4 條分段觸鬚、雙眼與菁英單眼、終戰黑墨粒子）。
    /// 2. 升級 9 張 Card3D 的濃墨覆蓋質感（#0B0912 ＋ 幽紫細框 ＋ CanvasGroup 0.3s 淡出）與黑霧／驅散粒子。
    /// 3. 於玩家桌前安全空位建立 4 格迷你實體道具擺件 TableItemProps3D（11 種辨識幾何造型＋雙向懸停連動情報欄）。
    /// 4. 綁定 TableCandleSystem3D 的 PostProcessVolume（執行期複本不汙染磁碟資產）與 PlayerHP_Text。
    /// </summary>
    public static class Table3DBossAndFxBuilderTool
    {
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string BossMaterialsFolder = "Assets/Materials/Table3D/BossInk";
        private const string PropsMaterialsFolder = "Assets/Materials/Table3D/Props";
        private const float TabletopSurfaceY = 0.784f;

        // 精算 1920x1080 座標：對面座位陰影處（肩膀 v≈0.81、雙眼 v≈0.86 高於 Boss 牌 0.838、兜帽頂 v≈0.90 低於 TopBar 0.92）
        private static readonly Vector3 BossPresenceWorldPos = new Vector3(0.00f, 0.56f, 0.86f);

        // 4 格桌前迷你實體道具擺件座標（玩家手牌左側與左排蠟燭之間的前桌沿空位，v≈0.283 高於左下玻璃盒 0.141、零穿模）
        private static readonly Vector3[] ItemPropSlotPositions =
        {
            new Vector3(-0.58f, TabletopSurfaceY, -0.68f),
            new Vector3(-0.49f, TabletopSurfaceY, -0.68f),
            new Vector3(-0.40f, TabletopSurfaceY, -0.68f),
            new Vector3(-0.31f, TabletopSurfaceY, -0.68f)
        };

        // 由 Table3DMasterSetupTool.RebuildAndSyncSampleScene3D 統一呼叫（精簡選單）
        public static void SetupBossInkPresenceAnd1HpFx()
        {
            // 0. 嚴格確保僅在 SampleScene_3D.unity 執行
            Scene activeScene = EnsureSampleScene3DOpen();
            if (activeScene.path != Target3DScenePath)
            {
                return;
            }

            Table3DLayoutRef layoutRef = FindComponentInScene<Table3DLayoutRef>(activeScene);
            if (layoutRef == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 Table3DLayoutRef",
                    "SampleScene_3D 中尚未建立 Table3D_Root。\n請先執行 Tools -> Holdem 3D -> 1. Setup SampleScene_3D & Whitebox。",
                    "確定");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Boss Ink Presence & 1HP FX");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 建立並存檔 Boss 暗影、黑霧粒子與迷你道具材質
            BossFxMaterials bossMats = CreateOrLoadBossMaterials();
            PropMaterials propMats = CreateOrLoadPropMaterials();

            // 2. 更新 BossPresenceAnchor 座標並冪等建置 BossInkPresence3D
            Transform bossAnchor = EnsureBossPresenceAnchor(layoutRef);
            BossInkPresence3D bossPresence = BuildBossInkPresence(layoutRef, bossAnchor, bossMats);

            // 3. 升級所有 9 張 Card3D 的濃墨質感（#0B0912 ＋ 幽紫細框）並補建墨蝕黑霧與驅散爆發粒子
            int upgradedCards = UpgradeAllCard3DInkVisualsAndParticles(layoutRef, bossMats);

            // 4. 建立 4 格桌前迷你實體道具擺件 TableItemProps3D
            TableItemProps3D itemProps = BuildTableItemProps(layoutRef, propMats);

            // 5. 綁定 Table3DLayoutRef、TableCandleSystem3D（PostProcessVolume & PlayerHP_Text）與 BattlePresenter3D
            WireAllReferences(activeScene, layoutRef, bossPresence, itemProps);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = bossPresence != null ? bossPresence.gameObject : layoutRef.gameObject;

            Debug.Log(
                "[Table3DBossAndFxBuilderTool] 完成步驟 21-B 與 1 HP 瀕死心跳演出建置！\n" +
                "- BossInkPresence3D：已於對面座位陰影處建置兜帽暗影、4 條分段觸鬚、雙眼與菁英單眼、終戰黑墨粒子（新增即時燈光 = 0）。\n" +
                $"- Card3D 墨蝕升級：已為 {upgradedCards} 張 3D 卡牌套用深濃暗墨覆蓋質感、CanvasGroup 淡出與黑霧／驅散爆發粒子。\n" +
                "- TableItemProps3D：已於桌前安全空位建置 4 格迷你實體擺件並接上雙向情報欄懸停與點擊觸發。\n" +
                "- 1 HP 演出：已綁定 TableCandleSystem3D 的 PostProcessVolume（執行期複本防資產汙染）與 PlayerHP_Text 心跳縮放。\n" +
                "- 請按 Ctrl+S 儲存 SampleScene_3D.unity 後按 Play 驗收！");
        }

        #region Materials

        private struct BossFxMaterials
        {
            public Material ShadowBody;
            public Material EyeSocket;
            public Material EyePupilHdr;
            public Material InkParticle;
        }

        private struct PropMaterials
        {
            public Material DarkCloth;
            public Material BrassGold;
            public Material CrimsonWax;
            public Material SilverMirror;
            public Material IvoryCard;
            public Material VioletAccent;
            public Material HoverGoldRing;
        }

        private static BossFxMaterials CreateOrLoadBossMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");
            EnsureFolderExists("Assets/Materials/Table3D", "BossInk");

            return new BossFxMaterials
            {
                ShadowBody = CreateOrUpdateLitMat(BossMaterialsFolder, "Mat_BossShadow.mat", HexColor("#07080B"), smoothness: 0.04f, metallic: 0.0f),
                EyeSocket = CreateOrUpdateLitMat(BossMaterialsFolder, "Mat_BossEyeSocket.mat", HexColor("#020204"), smoothness: 0.02f, metallic: 0.0f),
                EyePupilHdr = CreateOrUpdateLitMat(BossMaterialsFolder, "Mat_BossEyePupilHDR.mat", HexColor("#52C8E6"), smoothness: 0.35f, metallic: 0.0f, emission: HexColor("#52C8E6") * 1.8f),
                InkParticle = CreateOrUpdateParticleMat(BossMaterialsFolder, "Mat_InkMistParticle.mat", new Color(0.16f, 0.10f, 0.28f, 0.62f))
            };
        }

        private static PropMaterials CreateOrLoadPropMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");
            EnsureFolderExists("Assets/Materials/Table3D", "Props");

            return new PropMaterials
            {
                DarkCloth = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropDarkCloth.mat", HexColor("#4A4E58"), smoothness: 0.06f, metallic: 0.0f),
                BrassGold = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropBrassGold.mat", HexColor("#C89D46"), smoothness: 0.62f, metallic: 0.78f),
                CrimsonWax = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropCrimsonWax.mat", HexColor("#9E1F28"), smoothness: 0.34f, metallic: 0.05f),
                SilverMirror = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropSilverMirror.mat", HexColor("#B8C6D6"), smoothness: 0.88f, metallic: 0.85f),
                IvoryCard = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropIvoryCard.mat", HexColor("#E6DEC8"), smoothness: 0.14f, metallic: 0.0f),
                VioletAccent = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropVioletAccent.mat", HexColor("#6A38B8"), smoothness: 0.38f, metallic: 0.25f, emission: HexColor("#6A38B8") * 0.6f),
                HoverGoldRing = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropHoverGoldRing.mat", HexColor("#F5D276"), smoothness: 0.65f, metallic: 0.75f, emission: HexColor("#F5D276") * 1.65f)
            };
        }

        private static Material CreateOrUpdateLitMat(string folder, string fileName, Color color, float smoothness, float metallic, Color? emission = null)
        {
            string path = $"{folder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateParticleMat(string folder, string fileName, Color tintColor)
        {
            string path = $"{folder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", tintColor);

            Texture softTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-ParticleSystem.psd")
                              ?? AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (softTex != null) mat.SetTexture("_BaseMap", softTex);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        #endregion

        #region 1. BossInkPresence3D Builder

        private static Transform EnsureBossPresenceAnchor(Table3DLayoutRef layoutRef)
        {
            Transform anchor = layoutRef.BossPresenceAnchor;
            if (anchor == null)
            {
                Transform anchorsRoot = layoutRef.transform.Find("Table3D_Anchors") ?? layoutRef.transform;
                GameObject anchorObj = CreateChild("BossPresenceAnchor", anchorsRoot);
                Undo.RegisterCreatedObjectUndo(anchorObj, "Create BossPresenceAnchor");
                anchor = anchorObj.transform;
            }

            Undo.RecordObject(anchor, "Calibrate BossPresenceAnchor");
            anchor.position = BossPresenceWorldPos;
            anchor.eulerAngles = Vector3.zero;
            return anchor;
        }

        private static BossInkPresence3D BuildBossInkPresence(Table3DLayoutRef layoutRef, Transform bossAnchor, BossFxMaterials mats)
        {
            DestroyChildIfExists(layoutRef.transform, "BossInkPresence3D");

            GameObject root = CreateChild("BossInkPresence3D", layoutRef.transform);
            root.transform.position = bossAnchor.position;
            root.transform.rotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(root, "Create BossInkPresence3D");

            BossInkPresence3D presence = root.AddComponent<BossInkPresence3D>();
            GameObject presenceRoot = CreateChild("PresenceRoot", root.transform);
            GameObject bodyPivot = CreateChild("BodyPivot", presenceRoot.transform);

            // 1. 濃黑低反光兜帽與寬闊肩部剪影（總高約 0.34m，相對於 y=0.56 -> 頭頂位於 y=0.90 絕不被 TopBar 切頭）
            // 寬肩與斗篷軀幹
            CreateNoColliderPrimitive("Torso_Cloak", PrimitiveType.Capsule, bodyPivot.transform,
                localPos: new Vector3(0f, 0.10f, 0.02f),
                localScale: new Vector3(0.46f, 0.16f, 0.24f),
                material: mats.ShadowBody, castShadows: false);

            CreateNoColliderPrimitive("Shoulder_Left", PrimitiveType.Sphere, bodyPivot.transform,
                localPos: new Vector3(-0.20f, 0.14f, 0.01f),
                localScale: new Vector3(0.24f, 0.16f, 0.20f),
                material: mats.ShadowBody, castShadows: false);

            CreateNoColliderPrimitive("Shoulder_Right", PrimitiveType.Sphere, bodyPivot.transform,
                localPos: new Vector3(0.20f, 0.14f, 0.01f),
                localScale: new Vector3(0.24f, 0.16f, 0.20f),
                material: mats.ShadowBody, castShadows: false);

            // 兜帽頭部輪廓（前緣略微蓋住額頭，內部深暗）
            CreateNoColliderPrimitive("Hood_Outer", PrimitiveType.Sphere, bodyPivot.transform,
                localPos: new Vector3(0f, 0.255f, 0.00f),
                localScale: new Vector3(0.22f, 0.18f, 0.21f),
                material: mats.ShadowBody, castShadows: false);

            CreateNoColliderPrimitive("Hood_CowlTop", PrimitiveType.Sphere, bodyPivot.transform,
                localPos: new Vector3(0f, 0.295f, -0.015f),
                localScale: new Vector3(0.20f, 0.10f, 0.19f),
                material: mats.ShadowBody, castShadows: false);

            // 臉部暗影凹面（襯托發光雙眼）
            CreateNoColliderPrimitive("Face_ShadowVoid", PrimitiveType.Sphere, bodyPivot.transform,
                localPos: new Vector3(0f, 0.245f, -0.055f),
                localScale: new Vector3(0.155f, 0.125f, 0.11f),
                material: mats.EyeSocket, castShadows: false);

            // 2. 雙眼組（2 顆 3D 眼球，pivot 朝 -Z 看向玩家並由 LookAt 驅動追視鎖定牌）
            GameObject dualEyes = CreateChild("DualEyes_Group", bodyPivot.transform);
            Transform leftEye = BuildSingleEye("LeftEye_Pivot", dualEyes.transform, new Vector3(-0.044f, 0.252f, -0.095f), 0.026f, mats, out Renderer leftPupil);
            Transform rightEye = BuildSingleEye("RightEye_Pivot", dualEyes.transform, new Vector3(0.044f, 0.252f, -0.095f), 0.026f, mats, out Renderer rightPupil);

            // 3. 菁英「墨眼監場」專屬中央單眼（預設隱藏）
            GameObject eliteEyeGroup = CreateChild("EliteSingleEye_Group", bodyPivot.transform);
            Transform eliteEye = BuildSingleEye("EliteEye_Pivot", eliteEyeGroup.transform, new Vector3(0f, 0.252f, -0.100f), 0.042f, mats, out Renderer elitePupil);
            eliteEyeGroup.SetActive(false);

            // 4. 雙肩後側 4 條分段式彎曲暗墨觸鬚
            Transform[] tentacleRoots = new Transform[4];
            Transform[] tentacleTips = new Transform[4];
            (Vector3 pos, Vector3 euler, float len)[] tentacleSpecs =
            {
                (new Vector3(-0.23f, 0.14f, 0.06f), new Vector3(-12f, 0f,  34f), 0.24f),
                (new Vector3( 0.23f, 0.14f, 0.06f), new Vector3(-12f, 0f, -34f), 0.24f),
                (new Vector3(-0.30f, 0.11f, 0.09f), new Vector3(-18f, 0f,  52f), 0.22f),
                (new Vector3( 0.30f, 0.11f, 0.09f), new Vector3(-18f, 0f, -52f), 0.22f)
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject tRoot = CreateChild($"InkTentacle_{i}", bodyPivot.transform);
                tRoot.transform.localPosition = tentacleSpecs[i].pos;
                tRoot.transform.localEulerAngles = tentacleSpecs[i].euler;

                float segLen = tentacleSpecs[i].len * 0.52f;
                CreateNoColliderPrimitive("Seg_Base", PrimitiveType.Capsule, tRoot.transform,
                    localPos: new Vector3(0f, segLen * 0.5f, 0f),
                    localScale: new Vector3(0.046f, segLen * 0.55f, 0.046f),
                    material: mats.ShadowBody, castShadows: false);

                GameObject tTip = CreateChild("Seg_TipPivot", tRoot.transform);
                tTip.transform.localPosition = new Vector3(0f, segLen, 0f);
                tTip.transform.localEulerAngles = new Vector3(-16f, 0f, (i % 2 == 0) ? -20f : 20f);

                CreateNoColliderPrimitive("Seg_Tip", PrimitiveType.Capsule, tTip.transform,
                    localPos: new Vector3(0f, segLen * 0.45f, 0f),
                    localScale: new Vector3(0.028f, segLen * 0.48f, 0.028f),
                    material: mats.ShadowBody, castShadows: false);

                tentacleRoots[i] = tRoot.transform;
                tentacleTips[i] = tTip.transform;
            }

            // 5. 第 3 戰終局專屬緩慢上升黑墨微粒
            ParticleSystem stage3Ps = BuildStage3InkAuraParticles(bodyPivot.transform, mats.InkParticle);

            // 6. 綁定 BossInkPresence3D 所有欄位
            SerializedObject so = new SerializedObject(presence);
            SetObjRef(so, "presenceRoot", presenceRoot);
            SetObjRef(so, "bodyPivot", bodyPivot.transform);
            SetObjectArray(so, "tentacleRoots", tentacleRoots);
            SetObjectArray(so, "tentacleTips", tentacleTips);
            SetObjRef(so, "dualEyesGroup", dualEyes);
            SetObjRef(so, "leftEyePivot", leftEye);
            SetObjRef(so, "rightEyePivot", rightEye);
            SetObjRef(so, "leftPupilRenderer", leftPupil);
            SetObjRef(so, "rightPupilRenderer", rightPupil);
            SetObjRef(so, "eliteSingleEyeGroup", eliteEyeGroup);
            SetObjRef(so, "eliteEyePivot", eliteEye);
            SetObjRef(so, "elitePupilRenderer", elitePupil);
            SetObjRef(so, "stage3InkParticles", stage3Ps);
            SetObjRef(so, "layoutRef", layoutRef);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(presence);

            // 編輯模式下預設隱藏，進入戰鬥由 BattlePresenter3D 自動依對手啟用
            presenceRoot.SetActive(false);
            return presence;
        }

        private static Transform BuildSingleEye(string name, Transform parent, Vector3 localPos, float diameter, BossFxMaterials mats, out Renderer pupilRenderer)
        {
            GameObject eyePivot = CreateChild(name, parent);
            eyePivot.transform.localPosition = localPos;
            eyePivot.transform.localEulerAngles = new Vector3(0f, 180f, 0f); // 預設 +Z 面向 -Z 玩家方向

            // 深暗眼窩球體
            CreateNoColliderPrimitive("EyeSocket", PrimitiveType.Sphere, eyePivot.transform,
                localPos: Vector3.zero,
                localScale: new Vector3(diameter * 1.15f, diameter * 0.86f, diameter * 0.86f),
                material: mats.EyeSocket, castShadows: false);

            // 發光 HDR 瞳孔（置於 +Z 前緣，隨 LookAt 轉動清晰可見）
            GameObject pupil = CreateNoColliderPrimitive("PupilHDR", PrimitiveType.Sphere, eyePivot.transform,
                localPos: new Vector3(0f, 0f, diameter * 0.36f),
                localScale: new Vector3(diameter * 0.62f, diameter * 0.56f, diameter * 0.38f),
                material: mats.EyePupilHdr, castShadows: false);
            pupilRenderer = pupil.GetComponent<MeshRenderer>();
            pupilRenderer.receiveShadows = false;
            return eyePivot.transform;
        }

        private static ParticleSystem BuildStage3InkAuraParticles(Transform parent, Material inkMat)
        {
            GameObject psObj = CreateChild("Stage3InkAura_PS", parent);
            psObj.transform.localPosition = new Vector3(0f, 0.14f, 0.02f);
            psObj.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 3.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.056f);
            main.startColor = new Color(0.14f, 0.07f, 0.24f, 0.65f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 8f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.55f, 0.18f, 0.16f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = inkMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return ps;
        }

        #endregion

        #region 2. Upgrade Card3D Deep Ink Visuals & Mist/Dispel Particles

        private static int UpgradeAllCard3DInkVisualsAndParticles(Table3DLayoutRef layoutRef, BossFxMaterials mats)
        {
            Card3D[] cards = layoutRef.GetComponentsInChildren<Card3D>(true);
            int count = 0;

            for (int i = 0; i < cards.Length; i++)
            {
                Card3D card = cards[i];
                if (card == null) continue;

                // 升級正反面 InkOverlay 質感（#0B0912 濃墨底＋幽紫細框＋CanvasGroup 0.3s 淡出）
                CanvasGroup frontCg = UpgradeInkOverlayStyle(FindChildRecursive(card.transform, "FrontInkOverlay"));
                CanvasGroup backCg = UpgradeInkOverlayStyle(FindChildRecursive(card.transform, "BackInkOverlay"));

                // 在 VisualPivot 上建立／重建墨蝕黑霧與驅散爆發粒子
                Transform pivot = card.VisualPivot != null ? card.VisualPivot : card.transform;
                DestroyChildIfExists(pivot, "InkMist_PS");
                DestroyChildIfExists(pivot, "InkDispel_PS");

                ParticleSystem mistPs = BuildCardInkMistParticles(pivot, mats.InkParticle);
                ParticleSystem dispelPs = BuildCardInkDispelParticles(pivot, mats.InkParticle);

                SerializedObject so = new SerializedObject(card);
                SetObjRef(so, "inkMistParticles", mistPs);
                SetObjRef(so, "inkDispelParticles", dispelPs);
                SetObjRef(so, "frontInkCanvasGroup", frontCg);
                SetObjRef(so, "backInkCanvasGroup", backCg);
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(card);
                count++;
            }

            return count;
        }

        private static CanvasGroup UpgradeInkOverlayStyle(Transform overlayTrans)
        {
            if (overlayTrans == null) return null;

            Image bg = overlayTrans.GetComponent<Image>();
            if (bg != null)
            {
                Undo.RecordObject(bg, "Deep Obsidian Ink Color");
                bg.color = new Color(0.043f, 0.035f, 0.071f, 0.98f); // #0B0912 深濃暗墨
            }

            // 補上幽紫微發光細框
            Outline glowOutline = overlayTrans.GetComponent<Outline>();
            if (glowOutline == null)
            {
                glowOutline = Undo.AddComponent<Outline>(overlayTrans.gameObject);
            }
            Undo.RecordObject(glowOutline, "Ghostly Violet Ink Border");
            glowOutline.effectColor = new Color(0.49f, 0.30f, 1.0f, 0.78f);
            glowOutline.effectDistance = new Vector2(3f, -3f);

            // 高對比「墨」與「?」字樣
            TMP_Text glyph = FindChildComponent<TMP_Text>(overlayTrans, "InkGlyph_Text");
            if (glyph != null)
            {
                Undo.RecordObject(glyph, "Boost InkGlyph Contrast");
                glyph.color = new Color(0.93f, 0.89f, 1.0f, 1f);
            }

            TMP_Text qText = FindChildComponent<TMP_Text>(overlayTrans, "InkQuestion_Text");
            if (qText != null)
            {
                Undo.RecordObject(qText, "Boost InkQuestion Contrast");
                qText.color = new Color(0.76f, 0.65f, 0.98f, 0.96f);
            }

            CanvasGroup cg = overlayTrans.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = Undo.AddComponent<CanvasGroup>(overlayTrans.gameObject);
            }
            cg.alpha = 1f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
            return cg;
        }

        private static ParticleSystem BuildCardInkMistParticles(Transform pivot, Material inkMat)
        {
            GameObject psObj = CreateChild("InkMist_PS", pivot);
            psObj.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            psObj.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.046f);
            main.startColor = new Color(0.18f, 0.10f, 0.34f, 0.56f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 12;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.16f, 0.22f, 0.01f);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = inkMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            return ps;
        }

        private static ParticleSystem BuildCardInkDispelParticles(Transform pivot, Material inkMat)
        {
            GameObject psObj = CreateChild("InkDispel_PS", pivot);
            psObj.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            psObj.transform.localEulerAngles = new Vector3(0f, 90f, 0f); // 橫向刷散方向

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.036f);
            main.startColor = new Color(0.24f, 0.14f, 0.42f, 0.82f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 18;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.06f;

            ParticleSystem.SizeOverLifetimeModule sizeMod = ps.sizeOverLifetime;
            sizeMod.enabled = true;
            sizeMod.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = inkMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            return ps;
        }

        #endregion

        #region 3. TableItemProps3D (4 Mini Physical Prop Slots)

        private static TableItemProps3D BuildTableItemProps(Table3DLayoutRef layoutRef, PropMaterials mats)
        {
            DestroyChildIfExists(layoutRef.transform, "TableItemProps3D");

            GameObject root = CreateChild("TableItemProps3D", layoutRef.transform);
            Undo.RegisterCreatedObjectUndo(root, "Create TableItemProps3D");
            TableItemProps3D propsController = root.AddComponent<TableItemProps3D>();

            TableItemPropSlot3D[] slots = new TableItemPropSlot3D[ItemPropSlotPositions.Length];
            for (int i = 0; i < ItemPropSlotPositions.Length; i++)
            {
                slots[i] = BuildSinglePropSlot(i, root.transform, ItemPropSlotPositions[i], mats);
            }

            SerializedObject so = new SerializedObject(propsController);
            SetObjectArray(so, "propSlots", slots);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(propsController);
            return propsController;
        }

        private static TableItemPropSlot3D BuildSinglePropSlot(int slotIdx, Transform parent, Vector3 worldPos, PropMaterials mats)
        {
            GameObject slotObj = CreateChild($"TableItemPropSlot_{slotIdx}", parent);
            slotObj.transform.position = worldPos;
            TableItemPropSlot3D slotComp = slotObj.AddComponent<TableItemPropSlot3D>();

            // 精準 BoxCollider 供 BattlePresenter3D 防穿透射線懸停與點擊
            BoxCollider col = slotObj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.024f, 0f);
            col.size = new Vector3(0.068f, 0.056f, 0.068f);

            // 懸停金環底座（預設隱藏）
            GameObject hoverRing = CreateNoColliderPrimitive("HoverRing", PrimitiveType.Cylinder, slotObj.transform,
                localPos: new Vector3(0f, 0.002f, 0f),
                localScale: new Vector3(0.064f, 0.0018f, 0.064f),
                material: mats.HoverGoldRing, castShadows: false);
            hoverRing.SetActive(false);

            GameObject visualPivot = CreateChild("VisualPivot", slotObj.transform);

            // 強化版微亮金飾小點（預設隱藏）
            GameObject upgradedGlow = CreateNoColliderPrimitive("UpgradedAccent", PrimitiveType.Sphere, visualPivot.transform,
                localPos: new Vector3(0.024f, 0.010f, -0.022f),
                localScale: new Vector3(0.012f, 0.012f, 0.012f),
                material: mats.HoverGoldRing, castShadows: false);
            upgradedGlow.SetActive(false);

            // 建立 11 種迷你低多邊形道具造型（依 ItemType 動態切換顯示）
            GameObject[] shapes = new GameObject[11];

            // 0: ClothRoll（墨的擦拭布：捲布）
            shapes[0] = CreatePropShapeGroup("Shape_ClothRoll", visualPivot.transform);
            CreateNoColliderPrimitive("Roll", PrimitiveType.Cylinder, shapes[0].transform, new Vector3(0f, 0.014f, 0f), new Vector3(0.024f, 0.026f, 0.024f), mats.DarkCloth, true).transform.localEulerAngles = new Vector3(0f, 18f, 90f);

            // 1: BrassBell（莊家的鈴：小銅鈴）
            shapes[1] = CreatePropShapeGroup("Shape_BrassBell", visualPivot.transform);
            CreateNoColliderPrimitive("Dome", PrimitiveType.Sphere, shapes[1].transform, new Vector3(0f, 0.014f, 0f), new Vector3(0.044f, 0.028f, 0.044f), mats.BrassGold, true);
            CreateNoColliderPrimitive("Knob", PrimitiveType.Cylinder, shapes[1].transform, new Vector3(0f, 0.030f, 0f), new Vector3(0.012f, 0.006f, 0.012f), mats.BrassGold, false);

            // 2: WaxStamp（封蠟印章：紅蠟印＋木柄）
            shapes[2] = CreatePropShapeGroup("Shape_WaxStamp", visualPivot.transform);
            CreateNoColliderPrimitive("Base", PrimitiveType.Cylinder, shapes[2].transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.036f, 0.008f, 0.036f), mats.CrimsonWax, true);
            CreateNoColliderPrimitive("Handle", PrimitiveType.Cylinder, shapes[2].transform, new Vector3(0f, 0.028f, 0f), new Vector3(0.015f, 0.016f, 0.015f), mats.BrassGold, true);

            // 3: MirrorDisc（桌底鏡：微傾銀鏡片）
            shapes[3] = CreatePropShapeGroup("Shape_MirrorDisc", visualPivot.transform);
            GameObject disc = CreateNoColliderPrimitive("Mirror", PrimitiveType.Cylinder, shapes[3].transform, new Vector3(0f, 0.016f, 0f), new Vector3(0.046f, 0.003f, 0.046f), mats.SilverMirror, true);
            disc.transform.localEulerAngles = new Vector3(-22f, 0f, 0f);

            // 4: Scissors（碎牌剪：交叉雙刃）
            shapes[4] = CreatePropShapeGroup("Shape_Scissors", visualPivot.transform);
            CreateNoColliderPrimitive("BladeA", PrimitiveType.Cube, shapes[4].transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.056f, 0.005f, 0.009f), mats.SilverMirror, true).transform.localEulerAngles = new Vector3(0f, 26f, 0f);
            CreateNoColliderPrimitive("BladeB", PrimitiveType.Cube, shapes[4].transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.056f, 0.005f, 0.009f), mats.SilverMirror, true).transform.localEulerAngles = new Vector3(0f, -26f, 0f);

            // 5: LoadedDie（灌鉛骰：象牙方骰）
            shapes[5] = CreatePropShapeGroup("Shape_LoadedDie", visualPivot.transform);
            GameObject die = CreateNoColliderPrimitive("Die", PrimitiveType.Cube, shapes[5].transform, new Vector3(0f, 0.016f, 0f), new Vector3(0.030f, 0.030f, 0.030f), mats.IvoryCard, true);
            die.transform.localEulerAngles = new Vector3(0f, 22f, 0f);

            // 6: CardSlip（袖中備牌／拓印紙／畸形鬼牌：迷你折紙片）
            shapes[6] = CreatePropShapeGroup("Shape_CardSlip", visualPivot.transform);
            GameObject slip = CreateNoColliderPrimitive("Slip", PrimitiveType.Cube, shapes[6].transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.038f, 0.004f, 0.052f), mats.IvoryCard, true);
            slip.transform.localEulerAngles = new Vector3(-8f, 14f, 0f);

            // 7: ChalkStick（血粉筆：暗紅粉筆棒）
            shapes[7] = CreatePropShapeGroup("Shape_ChalkStick", visualPivot.transform);
            CreateNoColliderPrimitive("Chalk", PrimitiveType.Cylinder, shapes[7].transform, new Vector3(0f, 0.009f, 0f), new Vector3(0.014f, 0.028f, 0.014f), mats.CrimsonWax, true).transform.localEulerAngles = new Vector3(0f, -28f, 90f);

            // 8: BrassClip（移牌夾：黃銅夾片）
            shapes[8] = CreatePropShapeGroup("Shape_BrassClip", visualPivot.transform);
            CreateNoColliderPrimitive("Clip", PrimitiveType.Cube, shapes[8].transform, new Vector3(0f, 0.010f, 0f), new Vector3(0.040f, 0.014f, 0.024f), mats.BrassGold, true);

            // 9: PokerChip（噬魂籌碼：暗金圓籌碼）
            shapes[9] = CreatePropShapeGroup("Shape_PokerChip", visualPivot.transform);
            CreateNoColliderPrimitive("Chip", PrimitiveType.Cylinder, shapes[9].transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.044f, 0.005f, 0.044f), mats.BrassGold, true);

            // 10: PhantomToken（鬼手千術：幽紫微光羽章）
            shapes[10] = CreatePropShapeGroup("Shape_PhantomToken", visualPivot.transform);
            GameObject quill = CreateNoColliderPrimitive("Quill", PrimitiveType.Capsule, shapes[10].transform, new Vector3(0f, 0.014f, 0f), new Vector3(0.016f, 0.028f, 0.010f), mats.VioletAccent, true);
            quill.transform.localEulerAngles = new Vector3(-18f, 24f, 65f);

            for (int s = 0; s < shapes.Length; s++)
            {
                shapes[s].SetActive(s == 0);
            }

            SerializedObject so = new SerializedObject(slotComp);
            SetInt(so, "slotIndex", slotIdx);
            SetObjRef(so, "visualPivot", visualPivot.transform);
            SetObjRef(so, "hoverRingVisual", hoverRing);
            SetObjRef(so, "upgradedGlowVisual", upgradedGlow);
            SetObjectArray(so, "shapeMeshes", shapes);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(slotComp);

            return slotComp;
        }

        private static GameObject CreatePropShapeGroup(string name, Transform parent)
        {
            return CreateChild(name, parent);
        }

        #endregion

        #region 4. Cross-Component Wiring

        private static void WireAllReferences(
            Scene scene,
            Table3DLayoutRef layoutRef,
            BossInkPresence3D bossPresence,
            TableItemProps3D itemProps)
        {
            // 1. Table3DLayoutRef
            SerializedObject layoutSo = new SerializedObject(layoutRef);
            SetObjRef(layoutSo, "bossInkPresence", bossPresence);
            SetObjRef(layoutSo, "tableItemProps", itemProps);
            layoutSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(layoutRef);

            // 2. TableCandleSystem3D：綁定 PostProcessVolume 與頂部 PlayerHP_Text（供 1 HP 心跳縮放與執行期 Vignette 複本）
            TableCandleSystem3D candleSys = layoutRef.TableCandleSystem ?? FindComponentInScene<TableCandleSystem3D>(scene);
            if (candleSys != null)
            {
                GameObject playerHpObj = FindSceneObjectByName(scene, "PlayerHP_Text");
                SerializedObject cSo = new SerializedObject(candleSys);
                SetObjRef(cSo, "postProcessVolume", layoutRef.PostProcessVolume);
                SetObjRef(cSo, "playerHpTextTarget", playerHpObj != null ? playerHpObj.GetComponent<RectTransform>() : null);
                cSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(candleSys);
            }

            // 3. BattlePresenter3D
            BattlePresenter3D presenter3D = FindComponentInScene<BattlePresenter3D>(scene);
            if (presenter3D != null)
            {
                SerializedObject pSo = new SerializedObject(presenter3D);
                SetObjRef(pSo, "bossInkPresence", bossPresence);
                SetObjRef(pSo, "tableItemProps", itemProps);
                if (candleSys != null) SetObjRef(pSo, "tableCandleSystem", candleSys);
                pSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(presenter3D);
            }
        }

        #endregion

        #region Utilities

        private static Scene EnsureSampleScene3DOpen()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target3DScenePath) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 SampleScene_3D.unity",
                    $"找不到 {Target3DScenePath}。\n請先執行 Tools -> Holdem 3D -> 1. Setup SampleScene_3D & Whitebox。",
                    "確定");
                return default;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != Target3DScenePath)
            {
                if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return default;
                }
                active = EditorSceneManager.OpenScene(Target3DScenePath, OpenSceneMode.Single);
            }
            return active;
        }

        private static GameObject CreateChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreateNoColliderPrimitive(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (material != null) mr.sharedMaterial = material;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        private static void EnsureFolderExists(string parentFolder, string newFolderName)
        {
            string combined = $"{parentFolder}/{newFolderName}";
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parentFolder, newFolderName);
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        private static GameObject FindSceneObjectByName(Scene scene, string targetName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform t = FindChildRecursive(roots[i].transform, targetName);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform current, string targetName)
        {
            if (current == null) return null;
            if (current.name == targetName) return current;
            for (int i = 0; i < current.childCount; i++)
            {
                Transform found = FindChildRecursive(current.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            Transform found = FindChildRecursive(parent, childName);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        private static void SetObjRef(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string propName, T[] items) where T : Object
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray || items == null) return;
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        #endregion
    }
}
#endif
