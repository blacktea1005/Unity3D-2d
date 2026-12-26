#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 階段 6（步驟 21-A）10 根實體命火蠟燭、敵方遠側暗火墨焰與加注光影聯動建置工具：
    /// 選單：Tools -> Holdem 3D -> 4. Setup Life Candles & Stake FX
    /// - 嚴格僅對 Assets/Scenes/SampleScene_3D.unity 執行（絕不修改 SampleScene.unity）。
    /// - 效能硬性規範：完全不為任何蠟燭掛載即時 Point Light，僅用 URP HDR Emission 材質＋單發青煙／黑煙粒子。
    /// - 精算 16:9 無遮擋擺位：左桌沿 5 根（牌堆前後錯落）＋ 右桌沿 5 根（公牌與情報欄之間），索引 0..9 由內向外對稱排列；
    ///   對面 Boss 兩側配置 10 根敵方暗火載體（依敵方實際 maxHp 顯示）。
    /// - 順手微調右下角 BetStake_Box 高度與文字清晰度，讓投影機下「本手賭注」與「2 血」同樣清楚易讀。
    /// </summary>
    public static class Table3DCandleBuilderTool
    {
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string CandleMaterialsFolder = "Assets/Materials/Table3D/Candles";
        private const float TabletopSurfaceY = 0.784f;

        // 10 根玩家命火錨點（索引 0..9 由內側往外側對稱交錯 L1, R1, L2, R2, ..., L5, R5）
        // 經 1920x1080 透視投影精算：全部避開 9 張牌、右上方莊家牌堆、左上 Boss 盒、左下道具盒、右下按鈕盒與右側情報欄
        private static readonly Vector3[] PlayerCandlePositions =
        {
            new Vector3(-0.46f, TabletopSurfaceY, -0.48f), // 0: L1（最內側左，1 HP 最後殘火）
            new Vector3( 0.46f, TabletopSurfaceY, -0.48f), // 1: R1（最內側右）
            new Vector3(-0.62f, TabletopSurfaceY, -0.38f), // 2: L2
            new Vector3( 0.62f, TabletopSurfaceY, -0.38f), // 3: R2
            new Vector3(-0.74f, TabletopSurfaceY, -0.24f), // 4: L3
            new Vector3( 0.74f, TabletopSurfaceY, -0.24f), // 5: R3
            new Vector3(-0.82f, TabletopSurfaceY, -0.06f), // 6: L4
            new Vector3( 0.82f, TabletopSurfaceY, -0.08f), // 7: R4（公牌與情報欄間）
            new Vector3(-0.86f, TabletopSurfaceY,  0.12f), // 8: L5（Boss HUD 下方，完全不與牌堆穿模）
            new Vector3( 0.86f, TabletopSurfaceY,  0.08f)  // 9: R5（位於右上方牌堆前方 0.21m，絕不穿模）
        };

        // 右上方莊家側薄牌堆錨點（36 張短牌薄疊：0.21 × 0.045 × 0.30m）
        private static readonly Vector3 DealerDeckPosition = new Vector3(0.80f, TabletopSurfaceY, 0.44f);
        private static readonly Vector3 DealerDeckEuler = new Vector3(0f, -10f, 0f);
        private static readonly Vector3 DealerDeckMeshScale = new Vector3(0.21f, 0.045f, 0.30f);

        // 自然參差高度（0.06m ~ 0.10m）與直徑（0.024m ~ 0.031m）
        private static readonly float[] PlayerCandleHeights = { 0.096f, 0.092f, 0.080f, 0.084f, 0.072f, 0.076f, 0.066f, 0.070f, 0.062f, 0.064f };
        private static readonly float[] PlayerCandleDiameters = { 0.030f, 0.029f, 0.027f, 0.028f, 0.026f, 0.026f, 0.025f, 0.025f, 0.024f, 0.024f };

        // 10 根敵方遠側暗火錨點（對面 Boss 2 張牌左右對稱新月排列，避開左上 Boss 盒與右側情報欄）
        private static readonly Vector3[] EnemyFlamePositions =
        {
            new Vector3(-0.32f, TabletopSurfaceY, 0.52f), // 0: EL1
            new Vector3( 0.32f, TabletopSurfaceY, 0.52f), // 1: ER1
            new Vector3(-0.39f, TabletopSurfaceY, 0.44f), // 2: EL2
            new Vector3( 0.39f, TabletopSurfaceY, 0.44f), // 3: ER2
            new Vector3(-0.46f, TabletopSurfaceY, 0.54f), // 4: EL3
            new Vector3( 0.46f, TabletopSurfaceY, 0.54f), // 5: ER3
            new Vector3(-0.52f, TabletopSurfaceY, 0.45f), // 6: EL4
            new Vector3( 0.52f, TabletopSurfaceY, 0.45f), // 7: ER4
            new Vector3(-0.56f, TabletopSurfaceY, 0.36f), // 8: EL5
            new Vector3( 0.56f, TabletopSurfaceY, 0.36f)  // 9: ER5
        };

        private static readonly float[] EnemyCandleHeights = { 0.078f, 0.076f, 0.068f, 0.070f, 0.064f, 0.066f, 0.060f, 0.062f, 0.056f, 0.058f };

        // 由 Table3DMasterSetupTool.RebuildAndSyncSampleScene3D 統一呼叫（精簡選單）
        public static void SetupLifeCandlesAndStakeFx()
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
            Undo.SetCurrentGroupName("Setup Life Candles & Stake FX");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 建立並存檔蠟燭與粒子材質（Assets/Materials/Table3D/Candles/）
            CandleMaterials mats = CreateOrLoadCandleMaterials();

            // 2. 更新 DeckAnchor（等比縮小為薄牌堆並移至右上方莊家側空位）與對齊 10 根玩家蠟燭＋10 根敵方暗火錨點
            RelocateAndResizeDeckAnchor(layoutRef);

            Transform anchorsRoot = layoutRef.transform.Find("Table3D_Anchors");
            if (anchorsRoot == null)
            {
                GameObject anchorsObj = new GameObject("Table3D_Anchors");
                anchorsObj.transform.SetParent(layoutRef.transform, false);
                Undo.RegisterCreatedObjectUndo(anchorsObj, "Create Table3D_Anchors");
                anchorsRoot = anchorsObj.transform;
            }

            Transform[] playerCandleAnchors = RebuildAnchorGroup(anchorsRoot, "CandleAnchors", "CandleAnchor", PlayerCandlePositions);
            Transform[] enemyFlameAnchors = RebuildAnchorGroup(anchorsRoot, "EnemyFlameAnchors", "EnemyFlameAnchor", EnemyFlamePositions);

            // 3. 冪等重建所有實體蠟燭與敵方暗火（嚴禁掛載 Point Light）
            DestroyChildIfExists(layoutRef.transform, "Candles3D_Container");
            GameObject container = new GameObject("Candles3D_Container");
            container.transform.SetParent(layoutRef.transform, false);
            Undo.RegisterCreatedObjectUndo(container, "Create Candles3D_Container");

            GameObject playerGroup = CreateChild("PlayerLifeCandles", container.transform);
            LifeFlameCandle3D[] playerCandles = new LifeFlameCandle3D[PlayerCandlePositions.Length];
            for (int i = 0; i < PlayerCandlePositions.Length; i++)
            {
                playerCandles[i] = BuildCandleInstance(
                    $"PlayerCandle_{i}",
                    playerGroup.transform,
                    playerCandleAnchors[i].position,
                    waxHeight: PlayerCandleHeights[i],
                    waxDiameter: PlayerCandleDiameters[i],
                    phaseOffset: i * 1.17f,
                    isEnemyInkFlame: false,
                    mats: mats);
            }

            GameObject enemyGroup = CreateChild("EnemyInkFlames", container.transform);
            LifeFlameCandle3D[] enemyFlames = new LifeFlameCandle3D[EnemyFlamePositions.Length];
            for (int i = 0; i < EnemyFlamePositions.Length; i++)
            {
                enemyFlames[i] = BuildCandleInstance(
                    $"EnemyInkFlame_{i}",
                    enemyGroup.transform,
                    enemyFlameAnchors[i].position,
                    waxHeight: EnemyCandleHeights[i],
                    waxDiameter: 0.024f,
                    phaseOffset: i * 1.43f + 0.5f,
                    isEnemyInkFlame: true,
                    mats: mats);
            }

            // 4. 在 Table3D_Root 掛載並綁定 TableCandleSystem3D，並回綁 Table3DLayoutRef 與 BattlePresenter3D
            TableCandleSystem3D candleSystem = layoutRef.GetComponent<TableCandleSystem3D>();
            if (candleSystem == null)
            {
                candleSystem = Undo.AddComponent<TableCandleSystem3D>(layoutRef.gameObject);
            }

            WireTableCandleSystem(candleSystem, layoutRef, playerCandles, enemyFlames);
            WireLayoutRefCandles(layoutRef, playerCandleAnchors, enemyFlameAnchors, candleSystem);

            BattlePresenter3D presenter3D = FindComponentInScene<BattlePresenter3D>(activeScene);
            if (presenter3D != null)
            {
                SerializedObject pSo = new SerializedObject(presenter3D);
                SetObjRef(pSo, "tableCandleSystem", candleSystem);
                pSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(presenter3D);
            }
            else
            {
                Debug.LogWarning("[Table3DCandleBuilderTool] 場景中尚未掛載 BattlePresenter3D，建議接著執行 Tools -> Holdem 3D -> 3. Wire 3D Battle & Transparent HUD。");
            }

            // 5. 同步重新套用冪等 3D 透明 HUD 排版（單一真相來源，避免重複改寫 BetStake_Box 寬度）
            GameObject battlePanelObj = FindSceneObjectByName(activeScene, "BattlePanel");
            if (battlePanelObj != null)
            {
                Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                Table3DBattleWiringTool.ApplyTransparentBattleHudSlimming(battlePanelObj.transform, uiSprite);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = container;

            Debug.Log(
                "[Table3DCandleBuilderTool] 完成步驟 21-A：10 根實體命火蠟燭 ＋ 10 根敵方暗火墨焰建置與綁定！\n" +
                "- 效能確認：20 根燭火皆採 MaterialPropertyBlock HDR Emission ＋ 單發煙霧粒子，新增即時燈光數 = 0。\n" +
                "- 三態視覺：Lit（暖金／加注血紅／1 HP 殘火閃爍）、Extinguished（完整燭身冒青煙）、RemovedMaxHp（上限扣除壓扁為焦黑殘蠟）。\n" +
                "- 已微調右下角 BetStake_Box 高度與文字清晰度；請按 Ctrl+S 儲存 SampleScene_3D.unity。");
        }

        #region Materials

        private struct CandleMaterials
        {
            public Material HolderMetal;
            public Material PlayerWax;
            public Material EnemyWax;
            public Material Wick;
            public Material FlameHdr;
            public Material PlayerSmoke;
            public Material EnemySmoke;
        }

        private static CandleMaterials CreateOrLoadCandleMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");
            EnsureFolderExists("Assets/Materials/Table3D", "Candles");

            return new CandleMaterials
            {
                HolderMetal = CreateOrUpdateLitMat("Mat_CandleHolder.mat", HexColor("#1E2026"), smoothness: 0.45f, metallic: 0.78f),
                PlayerWax = CreateOrUpdateLitMat("Mat_CandleWax.mat", HexColor("#CBBFA6"), smoothness: 0.14f, metallic: 0.0f),
                EnemyWax = CreateOrUpdateLitMat("Mat_EnemyCandleWax.mat", HexColor("#1B1628"), smoothness: 0.18f, metallic: 0.05f),
                Wick = CreateOrUpdateLitMat("Mat_CandleWick.mat", HexColor("#141416"), smoothness: 0.05f, metallic: 0.0f),
                FlameHdr = CreateOrUpdateLitMat("Mat_FlameHDR.mat", HexColor("#FF9E2C"), smoothness: 0.15f, metallic: 0.0f, emission: HexColor("#FF9E2C") * 1.85f),
                PlayerSmoke = CreateOrUpdateSmokeParticleMat("Mat_PlayerSmokeParticle.mat", new Color(0.72f, 0.80f, 0.88f, 0.62f)),
                // 強化敵方遠端熄火青煙明度與不透明度（淡青灰），避免深黑材質與背後暗牆相乘後在 31° 遠距視角消失
                EnemySmoke = CreateOrUpdateSmokeParticleMat("Mat_EnemySmokeParticle.mat", new Color(0.72f, 0.88f, 0.96f, 0.80f))
            };
        }

        private static Material CreateOrUpdateLitMat(string fileName, Color color, float smoothness, float metallic, Color? emission = null)
        {
            string path = $"{CandleMaterialsFolder}/{fileName}";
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

        private static Material CreateOrUpdateSmokeParticleMat(string fileName, Color tintColor)
        {
            string path = $"{CandleMaterialsFolder}/{fileName}";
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

            // 設定為透明混合模式，避免產生不透明方塊
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", tintColor);

            Texture softTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-ParticleSystem.psd")
                              ?? AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (softTex != null)
            {
                mat.SetTexture("_BaseMap", softTex);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        #endregion

        #region Candle Geometry & One-Shot Smoke Particle

        private static LifeFlameCandle3D BuildCandleInstance(
            string name,
            Transform parent,
            Vector3 worldPos,
            float waxHeight,
            float waxDiameter,
            float phaseOffset,
            bool isEnemyInkFlame,
            CandleMaterials mats)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            Undo.RegisterCreatedObjectUndo(root, $"Create {name}");

            LifeFlameCandle3D candle = root.AddComponent<LifeFlameCandle3D>();

            // 1. 極簡深金屬燭台底座（高度 0.008m，上限扣除時仍保留此底座）
            float holderHalfH = 0.004f;
            float holderDiam = waxDiameter * 1.62f;
            GameObject holder = CreateNoColliderPrimitive(
                "HolderMesh",
                PrimitiveType.Cylinder,
                root.transform,
                localPos: new Vector3(0f, holderHalfH, 0f),
                localScale: new Vector3(holderDiam, holderHalfH, holderDiam),
                material: mats.HolderMetal,
                castShadows: false);

            // 2. 象牙／暗墨燭身（Unity Cylinder 預設高度 2m，故 scale.y = waxHeight * 0.5f）
            float holderTopY = holderHalfH * 2f;
            float waxHalfH = waxHeight * 0.5f;
            Vector3 waxLocalPos = new Vector3(0f, holderTopY + waxHalfH, 0f);
            Vector3 waxLocalScale = new Vector3(waxDiameter, waxHalfH, waxDiameter);
            GameObject wax = CreateNoColliderPrimitive(
                "WaxMesh",
                PrimitiveType.Cylinder,
                root.transform,
                localPos: waxLocalPos,
                localScale: waxLocalScale,
                material: isEnemyInkFlame ? mats.EnemyWax : mats.PlayerWax,
                castShadows: true);

            // 3. 炭黑燭芯
            float waxTopY = holderTopY + waxHeight;
            float wickHalfH = 0.0055f;
            GameObject wick = CreateNoColliderPrimitive(
                "WickMesh",
                PrimitiveType.Cylinder,
                root.transform,
                localPos: new Vector3(0f, waxTopY + wickHalfH, 0f),
                localScale: new Vector3(0.0032f, wickHalfH, 0.0032f),
                material: mats.Wick,
                castShadows: false);

            // 4. 水滴狀 HDR 發光火苗（Pivot 置於底部方便向上竄升縮放，零 Point Light）
            GameObject flamePivot = CreateChild("FlamePivot", root.transform);
            flamePivot.transform.localPosition = new Vector3(0f, waxTopY + wickHalfH * 1.7f, 0f);
            Vector3 flameBaseScale = isEnemyInkFlame
                ? new Vector3(0.017f, 0.032f, 0.017f)
                : new Vector3(0.018f, 0.038f, 0.018f);
            flamePivot.transform.localScale = flameBaseScale;

            GameObject flameMesh = CreateNoColliderPrimitive(
                "FlameMesh",
                PrimitiveType.Sphere,
                flamePivot.transform,
                localPos: new Vector3(0f, 0.5f, 0f),
                localScale: Vector3.one,
                material: mats.FlameHdr,
                castShadows: false);
            MeshRenderer flameRenderer = flameMesh.GetComponent<MeshRenderer>();
            flameRenderer.receiveShadows = false;

            // 5. 輕量單發熄滅煙霧粒子（Looping 關閉、PlayOnAwake 關閉，平時 0 耗能）
            ParticleSystem smokePs = BuildOneShotSmokeParticle(
                root.transform,
                localPos: new Vector3(0f, waxTopY + 0.014f, 0f),
                isEnemyInkFlame: isEnemyInkFlame,
                smokeMat: isEnemyInkFlame ? mats.EnemySmoke : mats.PlayerSmoke);

            // 6. SerializedObject 綁定 LifeFlameCandle3D
            SerializedObject so = new SerializedObject(candle);
            SetObjRef(so, "holderTransform", holder.transform);
            SetObjRef(so, "waxTransform", wax.transform);
            SetObjRef(so, "waxRenderer", wax.GetComponent<MeshRenderer>());
            SetObjRef(so, "wickTransform", wick.transform);
            SetObjRef(so, "flameTransform", flamePivot.transform);
            SetObjRef(so, "flameRenderer", flameRenderer);
            SetObjRef(so, "smokeParticles", smokePs);

            SetBool(so, "isEnemyInkFlame", isEnemyInkFlame);
            SetVector3(so, "normalWaxLocalPos", waxLocalPos);
            SetVector3(so, "normalWaxLocalScale", waxLocalScale);
            SetVector3(so, "normalFlameLocalScale", flameBaseScale);
            SetFloat(so, "phaseOffset", phaseOffset);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(candle);
            return candle;
        }

        private static ParticleSystem BuildOneShotSmokeParticle(
            Transform parent,
            Vector3 localPos,
            bool isEnemyInkFlame,
            Material smokeMat)
        {
            GameObject psObj = CreateChild("ExtinguishSmoke_PS", parent);
            psObj.transform.localPosition = localPos;
            psObj.transform.localEulerAngles = new Vector3(-90f, 0f, 0f); // 朝 +Y 緩慢飄升

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = isEnemyInkFlame ? 1.55f : 1.25f;
            main.startLifetime = isEnemyInkFlame
                ? new ParticleSystem.MinMaxCurve(1.10f, 1.55f)
                : new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
            main.startSpeed = isEnemyInkFlame
                ? new ParticleSystem.MinMaxCurve(0.16f, 0.30f)
                : new ParticleSystem.MinMaxCurve(0.12f, 0.23f);
            main.startSize = isEnemyInkFlame
                ? new ParticleSystem.MinMaxCurve(0.042f, 0.075f)
                : new ParticleSystem.MinMaxCurve(0.026f, 0.048f);
            main.startColor = isEnemyInkFlame
                ? new Color(0.80f, 0.92f, 0.98f, 0.90f)
                : new Color(0.74f, 0.82f, 0.90f, 0.72f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = isEnemyInkFlame ? 24 : 16;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, isEnemyInkFlame ? (short)14 : (short)8) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.008f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve growCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, growCurve);

            ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.85f, 0.18f), new GradientAlphaKey(0.0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = smokeMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return ps;
        }

        #endregion

        #region Anchors, Wiring & BetStake Readability Polish

        private static void RelocateAndResizeDeckAnchor(Table3DLayoutRef layoutRef)
        {
            if (layoutRef == null || layoutRef.DeckAnchor == null) return;
            Transform deck = layoutRef.DeckAnchor;
            Undo.RecordObject(deck, "Relocate DeckAnchor to Upper-Right Dealer Side");
            deck.localPosition = DealerDeckPosition;
            deck.localEulerAngles = DealerDeckEuler;

            Transform mesh = deck.Find("PlaceholderMesh");
            if (mesh != null)
            {
                Undo.RecordObject(mesh, "Resize DeckAnchor Mesh to Thin 36-Card Stack");
                mesh.localPosition = new Vector3(0f, DealerDeckMeshScale.y * 0.5f, 0f);
                mesh.localScale = DealerDeckMeshScale;
            }
        }

        private static Transform[] RebuildAnchorGroup(Transform anchorsRoot, string groupName, string prefix, Vector3[] positions)
        {
            DestroyChildIfExists(anchorsRoot, groupName);
            GameObject group = CreateChild(groupName, anchorsRoot);

            Transform[] anchors = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject anchor = CreateChild($"{prefix}_{i}", group.transform);
                anchor.transform.localPosition = positions[i];
                anchors[i] = anchor.transform;
            }
            return anchors;
        }

        private static void WireTableCandleSystem(
            TableCandleSystem3D system,
            Table3DLayoutRef layoutRef,
            LifeFlameCandle3D[] playerCandles,
            LifeFlameCandle3D[] enemyFlames)
        {
            SerializedObject so = new SerializedObject(system);
            SetObjRef(so, "layoutRef", layoutRef);
            SetObjectArray(so, "playerCandles", playerCandles);
            SetObjectArray(so, "enemyFlames", enemyFlames);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(system);
        }

        private static void WireLayoutRefCandles(
            Table3DLayoutRef layoutRef,
            Transform[] playerCandleAnchors,
            Transform[] enemyFlameAnchors,
            TableCandleSystem3D candleSystem)
        {
            SerializedObject so = new SerializedObject(layoutRef);
            SetObjectArray(so, "candleAnchors", playerCandleAnchors);
            SetObjectArray(so, "enemyFlameAnchors", enemyFlameAnchors);
            SetObjRef(so, "tableCandleSystem", candleSystem);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(layoutRef);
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

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetFloat(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = value;
        }

        private static void SetVector3(SerializedObject so, string propName, Vector3 value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.vector3Value = value;
        }

        #endregion
    }
}
#endif
