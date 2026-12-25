# 專案規格書：《開牌之前》（Before the Showdown）

> **規格版本**：v3.0（第一波 36 張短牌 10 HP 博弈 ＋ 第二波雙牌堆／4 烙印／12 分級道具方案 B／花錢續用 ＋ 第三波「染墨前廳」10 步分支地圖／普通與菁英賭徒／8 則未知事件）  
> **正式名稱**：《開牌之前》（Before the Showdown）｜**Unity Product Name**：`BeforeTheShowdown`

---

## 1. 開發環境與嚴格規範（給 AI 開發者必讀）
- **引擎**：Unity 6（6000.3.19f1, URP 17.3），單一場景 `MainGameScene`，解析度 1920x1080。
- **開發階段**：
  - **目前（階段一）**：2D Canvas UI（TextMeshPro）完成完整肉鴿遊戲框架與數值驗證。
  - **之後（階段二）**：卡牌、Boss、桌面道具改為 3D 表現（方案 A：3D 牌桌 + 2D HUD）。規則邏輯不得因 3D 化而改動。
- **現有核心腳本**：`Assets/Card/Card.cs`、`Deck.cs`、`HandEvaluator.cs`、`Assets/Scripts/Core/EnemyProfile.cs` 已驗證。一律呼叫 `HandEvaluator.EvaluateHoldEm(holeCards, communityCards)`（支援 **5～7 張**選最強 5 張，正統 36 張短牌規則，同點數最多算四條，自動忽略 `isCurseBlank` 廢牌並展開單張 `isWildcard` 全 36 種組合）。
- **表現層分離（3D 預備零廢工）**：`GameManager` 只透過 `ICardView` 操作卡牌（2D 實作 `CardUI`、3D 實作 `Card3D`，以 `use3DCards` 切換），並透過 `IBattlePresenter`（2D 預設 `BattlePresenter2D`，透過 `[SerializeField] MonoBehaviour battlePresenterSource` 注入，階段 6 直接拖曳替換 `BattlePresenter3D`）以 Coroutine 佇列執行 Boss 開場字幕、發牌、敵方能力、暗眼窺牌、道具使用、開牌翻牌與結算演出；演出期間統一由 `isPresenting` 鎖定牌桌互動防止連點重入。
- **輕量底部 Boss 對話字幕條（`BossSubtitleBar`，無 2D 立繪／無全屏黑幕）**：僅針對 `EnemyCategory.Boss` 於開戰第一手發牌前由 `IBattlePresenter.PlayBossIntroSequence` 呼叫 `BossSubtitleBarController`（Bottom-Center `1280 × 200` 半透明暗色字幕條，獨立層級不受 `isPresenting` 牌桌鎖影響；淡入淡出 0.2s、打字機 0.028s/字、點擊字幕條／Space／Enter 快顯與推進、右上 `[ 跳過 ]` 鈕），未來階段 6 3D 運鏡抬頭看 Boss 時直接沿用；以 `PlayerPrefs` 鍵值 `BossIntroSeen_{areaId}_{enemyId}` 區分首次完整版（`introLines`）與重遇精簡版（`repeatIntroLines`），支援 `{playerHP}` 與 `{bossHP}` 動態替換。Editor 提供 `Tools -> Holdem UI -> Reset Boss Intro Seen Flags` 一鍵重置已讀紀錄。
- **純資料側邊固定情報面板（`BattleInspectorPanel`）防洩漏規範**：固定於戰鬥右側欄位（`300 × 960`），由 `BattleInspectorPanelController` 提供純資料方法 `ShowItemInfo`／`ShowCardInfo`／`ShowDefaultOverview` 供 2D `UIHoverInspectable` 與未來 3D Raycast 共用；**嚴禁存取或洩漏蓋牌（`isFaceUp == false`）與沾墨牌（`isInked == true`）的點數、花色或任何內部屬性**。
- **輕量生涯戰績（`CareerStats`）**：使用 `PlayerPrefs`（前綴 `BTS_Career_`）紀錄總場次、通關數、最高步數（1～10）、單手最高傷害與歷史最強成牌；顯示於主選單左下角 `CareerStats_Box`（`340 × 185`），刷新單手最高傷害時於結算畫面顯示金色提示，並提供 `Tools -> Holdem UI -> Reset Career Stats` 一鍵歸零。
- **禁止修改場景與 Prefab 檔**：絕對不要直接修改 `.unity` 或 `.prefab` YAML 檔案；場景物件一律透過 Editor 工具（`Tools -> Holdem UI -> Auto-Setup InkCloth Panel & Wire All Managers`）以 Unity API 自動建立與綁定。
- **UI 綁定規範**：所有 UI 參照一律使用 `[SerializeField]` 暴露在 Inspector，禁止使用 `GameObject.Find`。

---

## 2. 正統 36 張短牌規則與 10 HP 博弈機制

### 2.1 正統 36 張短牌（6+ Hold'em）
- **牌堆組成**：移除所有 `2～5`，全場僅發 **`6～A`**（4 花色 × 9 點數 = **36 張**）。
- **牌型大小順序**（**同花大於葫蘆**）：
  `皇家同花順 ＞ 同花順 ＞ 四條 ＞ 同花 ＞ 葫蘆 ＞ 順子 ＞ 三條 ＞ 兩對 ＞ 一對 ＞ 高牌`
- **順子判定**：
  - 最小順子為 **`A-6-7-8-9`**（最大牌計為 `9`，小於 `6-7-8-9-10`）。
  - 最大順子維持 `10-J-Q-K-A`（最大牌計為 `14`）。
- **同點數四條與重複牌**：
  - 同點數最多算四條（五張同點數補 `0` 踢腳，確保 6～7 張選 5 時優先取異點踢腳牌）。
  - 道具（拓印紙、擦拭布備用效果、鈴鐺強化保底）造成場上重複牌視為合法並正常計算。
- **常駐 `[規則]` 浮窗與主選單雙分頁**：`StartMenu` 顯示 `開牌之前 / BEFORE THE SHOWDOWN` 與三顆主鈕（`坐上牌桌`／`牌桌規則`／`道具圖鑑`）；戰鬥中 `TopBar_HUD` 右側提供 `[規則]` 按鈕共用雙分頁 `RulesPopupPanel`（分頁 1 精簡規則，分頁 2 動態讀取全部 13 件道具與 4 種烙印）。

### 2.2 生命值、傷害數值與戰鬥額外賞金（皆暴露於 `GameManager` Inspector）
- **玩家生命**：開局與上限 **`10 HP`**，**生命值跨戰鬥保留**，僅能透過綠洲、事件、血契烙印或平手獎勵回復。
- **傷害與賭注參數**：
  - `baseDamage = 2`（基礎賭注 2 血）
  - `raisedDamage = 4`（加注後賭注 4 血；單手雙方合計最多加注 1 次）
  - `foldDamage = 1`（棄牌止損扣玩家 1 血；棄牌不觸發開牌、偽相與結算型烙印）
  - `bigHandBonusDamage = 1`、`superHandDamageMultiplier = 2`（**僅玩家觸發兩段式暴擊**：玩家以**葫蘆／同花**獲勝額外 `+1 HP`；以**四條／同花順（含皇家同花順）**獲勝本手賭注傷害 `×2`（道具與印記固定加傷於倍率後另計，不重複吃 `×2`）；**敵方絕不觸發任何大牌暴擊**）
- **戰鬥額外賞金**：
  - **無傷通關**：整場戰鬥未損失任何生命值（`tookDamageThisBattle == false`），戰後額外 `+2 金`。
  - **加注終結**：於加注狀態（`isRaisedThisHand == true`）擊倒敵人，戰後額外 `+2 金`。

### 2.3 單手流程、加注／棄牌與平手 4 鈕
1. **發牌**：玩家自 `currentHandPlayerDeck`（由 `masterPlayerDeck` 深拷貝洗牌，若本戰有碎鏡廢牌則暫時混入）抽 2 張；敵方與 5 張公開牌自 `dealerDeck` 發放。
2. **開局效果與跨戰狀態**：
   - 【暗眼】手牌立即翻開敵方未公開手牌；【靈視】於每戰第 1 手自動偷看敵方 1 張手牌；【致幻】於每戰第 1 手隨機讓玩家 1 張手牌沾墨（可由 `InkCloth` 或 `BloodChalk+` 清除，本手結束解除）。
   - 依 `EnemyProfile` 執行敵方開場能力（【墨蝕】／【追視】）。
3. **莊家破綻（Boss Tell）與主動喊注（提前至玩家操作前）**：
   - 每手於 `IntentDesc_Text` 顯示敵方破綻觀察線索（高牌與三條以上共用安靜台詞保留詐唬空間）與生效中的祭壇／事件狀態標籤。
   - 若本手尚未加注且敵方 `HP > 2`，當敵方持有兩對以上、或具備偽相且場上有沾墨牌能湊三條時，有 **35%～50%** 機率提前喊出加注（`4 HP`）。
4. **玩家操作期**：不限次數使用道具，可按 **`加注（4血）`** 或 **`棄牌（-1血）`**，決定後按 **`開牌`**。
5. **敵方開牌前能力**：若未被【噬魂籌碼】或祭壇祝福封鎖，發動【偽相】（保底防呆：牌堆不足或湊不到目標時保留原沾墨牌不拋例外）。
6. **比牌結算、烙印觸發與平手 4 鈕**：
   - 若敵方具 `immuneToHighCardAndOnePair`（墨眼監場），玩家以高牌或一對比贏時傷害歸零（敵方不受傷，玩家不倒扣血）。
   - 若玩家身上具【債主追殺】，敵方勝出時基礎傷害額外 `+1 HP`。
   - **平手雙方皆不扣血**：彈出 `TieDecisionPanel` 四選一（加倍贏回 2 HP／贏拿隨機道具／贏強化 1 件道具／拒絕加倍平穩發下一手）。
7. 敵方生命歸零 → 結算基礎賞金＋額外賞金＋專屬／高階道具掉落（滿包觸發 `ItemOverflowPanel`）→ 推進步數返回 `MapPanel`（或第 10 步通關結算）；玩家生命歸零 → `ResultPanel` 顯示「倒在染墨前廳 第 X / 10 步（對手名稱）」。

---

## 3. 第一區域「染墨前廳」敵人設定（`EnemyProfile`）

| 敵人名稱 | 階級 (`EnemyCategory`) | 血量 | 基礎賞金 | 能力與被動 | 戰利品掉落 |
| :--- | :---: | :---: | :---: | :--- | :--- |
| **沾墨學徒** | `Mob`（普通） | `4 HP` | `6 金` | 開場【墨蝕】（隨機 1 張公開牌沾墨） | 無 |
| **墨眼監場** | `Elite`（菁英） | `6 HP` | `10 金` | 開場【追視】（鎖定 1 張公開牌）＋被動`immuneToHighCardAndOnePair`（高牌與一對對其造成 0 傷害，玩家不倒扣血） | 必掉 1 件隨機 T2 或 T3 通用道具（滿包走 `ItemOverflowPanel`） |
| **墨・第 1 戰** | `Boss` | `6 HP` | `8 金` | 開場【墨蝕】（隨機 2 張公開牌沾墨） | 首次輸掉一手必掉專屬道具 **「墨的擦拭布」**（滿包暫擴至 5 格插索引 0） |
| **墨・第 2 戰** | `Boss` | `8 HP` | `10 金` | 【墨蝕】（2 張）＋【追視】（鎖定 1 張未沾墨公開牌） | 無 |
| **墨・第 3 戰** | `Boss` | `10 HP` | `12 金` | 【墨蝕】＋【追視】＋開牌前【偽相】（沾墨牌替換成最有利牌，牌堆不足保底保留原牌） | 擊敗突破第一區域「染墨前廳」 |

---

## 4. 不對稱 36 張雙牌堆、4 種烙印與 12+1 分級道具
- **雙牌堆架構**：
  - `masterPlayerDeck`（玩家永久專屬手牌庫）：開局初始化為 36 張短牌（6～A），跨戰保留，最少可精簡至 `10` 張；每手開局深拷貝洗牌為 `currentHandPlayerDeck`，專責發玩家 2 張手牌與「袖中備牌／畸形鬼牌+」抽牌。單手內的臨時改動與移牌夾交換絕不污染永久牌庫。
  - `dealerDeck`（莊家系統牌堆）：每戰使用標準 36 張短牌，專責發敵方 2 張手牌與 5 張公開牌（不足時重洗非場上牌）。
- **4 種牌面烙印（同點數批量烙印・玩家手牌持有即生效・棄牌絕不觸發結算型烙印）**：
  - `DarkEye`（暗眼）：發牌或透過袖中備牌／畸形鬼牌+／移牌夾／鬼手千術新抽入或換入手牌時**立即觸發**，每張自動翻開偷看對手 1 張未公開手牌（最多 2 張）。
  - `BloodPact`（血契）：開牌結算時，若玩家手牌持有至少 1 張血契牌，不論勝負回復 `1 HP`、若玩家獲勝改回 `2 HP`（不超過上限；**單手上限觸發 1 次**）。
  - `Gilded`（鍍金）：開牌結算時，玩家手牌中每張鍍金牌不論勝負給予 `+2 金`、若玩家獲勝改給 `+4 金`。
  - `Heavy`（重擊）：開牌且玩家獲勝時，玩家手牌中每張重擊牌額外造成 `+2 HP` 最終傷害（累加於兩段式暴擊倍率之後）。
- **開局道具、商店貨架與背包防呆**：
  - 開局隨機配發 **1 件 T1 + 1 件 T2**（不重複）。
  - 商店 3 格固定為 **T1（4金）＋ T2（6金）＋ 70% T2 / 30% T3（6～8金）**，不重複；刷新貨架首次 `2 金`（單次造訪每刷新一次 `+1`）。
  - 出售價格：`Mathf.Max(1, price / 2) + (isUpgraded ? 2 : 0)`。
  - 背包上限 4 格；一般滿包觸發 `ItemOverflowPanel`（放棄 `+4 金` 或賣出替換）；墨首敗掉落擦拭布暫擴 5 格插索引 0；每手道具次數不限；無合法目標直接阻擋。

| 階級／價格 | 道具 ID / 名稱 | 基礎效果 | 鐵匠強化後 |
| :---: | :--- | :--- | :--- |
| T1｜4 金 | `SleeveCard`（袖中備牌） | 棄 1 手牌，從 `currentHandPlayerDeck` 抽 1 張替換。 | 連抽 2 張，優先選能湊同花者，否則取高點數。 |
| T1｜4 金 | `UnderTableMirror`（桌底鏡） | 偷看對手 1 張未公開手牌至本手結束。 | 一次偷看 2 張，且本手玩家喊加注獲勝額外 `+1` 傷。 |
| T1｜4 金 | `LoadedDie`（灌鉛骰） | 選 1 張可見未鎖定牌隨機 `+1/-1`（6 必 +1、A 必 -1）；`+1` 時 `+2 金`。 | 改為自選 `+1/-1`，且必定 `+2 金`。 |
| T1｜4 金 | `WaxSeal`（封蠟印章） | 選 1 張可見未鎖定公牌蓋封蠟，免疫敵方能力與鈴鐺重洗。 | 單次可封蠟最多 2 張；以順子／同花／同花順勝出且封蠟牌進入最強 5 張時額外 `+1` 傷。 |
| T2｜6 金 | `DealersBell`（莊家的鈴） | 保留鎖定與封蠟公牌，其餘從 `dealerDeck` 重發並清墨。 | 重發保底 2 張與自己任一手牌同花色。 |
| T2｜6 金 | `CardShifterClip`（移牌夾） | 互換自己 1 手牌與場上 1 可見未鎖定公牌。 | 可指定沾墨牌（清墨互換），且換回手牌點數 `+1`（上限 A）。 |
| T2｜6 金 | `Scissors`（碎牌剪） | 丟棄 1 張可見未鎖定公牌（最少留 4 張）。 | 可剪沾墨牌，最少保留降至 **3 張**。 |
| T2｜6 金 | `BloodChalk`（血粉筆） | 選 1 張可見未鎖定牌，透過 `SuitPickerPanel` 指定花色。 | 可依序選最多 **2 張**（含沾墨公牌／沾墨手牌並清墨）改為指定花色。 |
| T3｜8 金 | `RubbingPaper`（拓印紙） | 複製來源牌覆蓋至未鎖定公牌位（臨時牌，結算消失）。 | 可覆蓋沾墨位，並將來源牌乾淨複本**永久加入 `masterPlayerDeck`**。 |
| T3｜8 金 | `PhantomHand`（鬼手千術） | 選自己 1 手牌與對手 1 手牌強制交換（未公開則隨機）。 | 先看對手全部 2 張，自選要搶的對手手牌與交出的自己手牌。 |
| T3｜8 金 | `SoulPactChip`（噬魂籌碼） | 消耗 1 HP（HP≤1 不可用），勝方傷害 `+2 HP` 且封鎖敵方開牌前能力。 | 不再消耗自身 HP，直接觸發 `+2 HP` 傷害與封鎖開牌前能力。 |
| T3｜8 金 | `JokerWildcard`（畸形鬼牌） | 單手限 1 次：選自己 1 手牌化為臨時萬能牌。 | 同時從專屬牌庫看 2 選 1 替換另一張手牌（可保留原牌）；含萬能牌獲勝回 `1 HP`。 |
| Boss｜3 金 | `InkCloth`（墨的擦拭布） | 優先擦 1 沾墨牌（支援公牌與致幻沾墨手牌）；無墨時調 1 可見未鎖定牌 `±1`（6～A）。 | 一次全擦場上與手牌墨汁；無墨時調點最多 2 格（6～A）。 |

---

## 5. 第一區域「染墨前廳」10 步分支地圖與五大節點

### 5.1 正式 10 步路線（`MapGenerator.useShortMvpMap = false`）與染墨卷軸連線路徑圖
- `TopBar_HUD` 顯示 **`染墨前廳｜第 X / 10 步`**。
- **`MapPanel` 染墨卷軸連線路徑圖**：中央配置 `1740 × 780` 半透明暗墨卷軸框 `MapScroll_Frame`（細暗金外框，未來可直接疊於 3D 牌桌上方），內含三層（`MapLines_Container` 連線底層 → `MapNodes_Container` 節點層 → `MapOverlay_Bar` 頂部進度標題／底部懸停預告／色標圖例）。
  - **有機錯位**：每局開新局產生固定 `runLayoutSeed`，對非首尾節點套用 X `±10px`、Y `±14px` 微錯位，返回地圖時位置穩定不亂跳。
  - **四態連線（`MapPathVisualController`）**：已走過實際路徑（5px 亮金實線）、下一步可選分岔（3.5px 暖白虛線）、未來未到路徑（2.5px 淡灰虛線 `alpha 0.32`）、已錯過支線（2px 暗灰線 `alpha 0.12`），線段自動避開節點半徑且 `raycastTarget = false`。
  - **四態節點（`MapNodeVisual`）**：Boss 節點（第 1/5/10 步）放大 `1.28x`；可點擊節點呼吸縮放（`1.00~1.07`）＋懸停 `1.12x` 並於底部顯示詳情預告；已通關節點顯示朱印通關標記；已錯過節點壓暗 `0.35`；未來節點 `0.68` 並保留類型色標。
- **開局流程（短序章 → 先覽地圖 → 手動進第 1 戰）**：點擊主選單「坐上牌桌」先初始化新局資料；若尚未看過序章（`PlayerPrefs` 鍵值 `BTS_PrologueSeen` 為 `0`，或勾選 `alwaysPlayPrologue`），先播放 3 句全螢幕純黑短序章 `ProloguePanel`（`PrologueController` 管理 0.35s 淡入、0.2s 防誤觸、全螢幕點擊／Space／Return 推進與右上 `[ 跳過 ]`，Editor 提供 `Tools -> Holdem UI -> Reset Prologue Seen Flag` 重置）；序章結束（或已看過）即開啟 10 步染墨卷軸地圖，由玩家親手點擊呼吸發光的第 1 步（墨・初遇）才正式開戰。

| 步數 | 節點類型與選項 |
| :---: | :--- |
| 第 1 步 | **Boss**：墨・第 1 戰（6 HP｜墨蝕） |
| 第 2 步 | **分岔**：`商店` ／ `未知事件` |
| 第 3 步 | **普通戰**：沾墨學徒（4 HP｜墨蝕×1） |
| 第 4 步 | **分岔**：`鐵匠` ／ `祭壇` ／ `綠洲` |
| 第 5 步 | **Boss**：墨・第 2 戰（8 HP｜墨蝕＋追視） |
| 第 6 步 | **分岔**：`商店` ／ `鐵匠` ／ `未知事件` |
| 第 7 步 | **菁英戰**：墨眼監場（6 HP｜追視＋高牌一對無傷｜掉 T2/T3 道具） |
| 第 8 步 | **分岔**：`祭壇` ／ `綠洲` ／ `未知事件` |
| 第 9 步 | **戰前前哨站**：`商店` ／ `鐵匠` ／ `綠洲` |
| 第 10 步 | **最終 Boss**：墨・第 3 戰（10 HP｜墨蝕＋追視＋偽相 → 通關結算） |

> 開發測試可於 `MapGenerator` Inspector 勾選 `useShortMvpMap = true` 切換為 5 步快測路線（墨1 → 整備 → 墨2 → 整備 → 墨3）。

### 5.2 四大整備地點（全地點支援花錢續用）
1. **商店（Shop）**：固定 T1 / T2 / (70% T2, 30% T3) 分級 3 格貨架＋刷新（`2 金`起，每次 `+1`）＋出售分頁。
2. **鐵匠（Blacksmith）**：依整局累計次數遞增計價，同趟金幣足夠即可連續使用：
   - ① 強化道具：整局第 1 次免費，之後 `6 金`起每次 `+2 金`（每件最高 1 階）。
   - ② 批量撕牌（一次自選撕 3 張）：`5 金`起，整局每次 `+3 金`（最低精簡至 10 張；事件免費撕牌不計入鐵匠累計次數）。
   - ③ 同點數批量烙印（一次烙 4 張同點數未烙印牌）：`8 金`起，整局每次 `+3 金`（從 4 種印記隨機 2 選 1）。
3. **祭壇（Altar）**：隨機出現一組「限制＋祝福」契約（每趟限簽 1 份）；可「獻祭重抽契約（`3 金`起，同趟每次 `+2 金`）」，簽約後關閉重抽。
4. **綠洲（Oasis）**：首次免費回復 `3 HP`；之後同趟可「付費調養（`4 金`回 `2 HP`，每次 `+2 金`）」。

---

## 6. 8 則修訂版未知事件（？格）與跨戰狀態
- 單局內以 `usedEventIds` 追蹤，絕不重複抽到同一則（8 則全抽完才重洗）。
- **跨戰狀態（開新局歸零）**：
  - `hasDebtCollectorCurse`（【債主追殺】：之後每戰敵方勝出傷害 `+1 HP`）
  - `hasSpiritSightBlessing`（【靈視】：每戰第 1 手發牌後自動偷看 1 張敵方手牌）
  - `hasHallucinationCurse`（【致幻】：每戰第 1 手玩家隨機 1 張手牌沾墨，可被擦拭布／血粉筆+ 清除）
  - `nextBattleTempBlankCards`（下場戰鬥專屬牌庫暫時混入 N 張 0 點無花色 `isCurseBlank` 碎鏡廢牌，該戰結束清除）
  - `nextBattleEnemyBonusHP`（下場戰鬥敵方最大與當前 HP 額外 `+N`，進戰套用後歸零）

| # | 事件名稱 | 高風險選項 | 保守選項 |
| :-: | :--- | :--- | :--- |
| 1 | **斷指老千的殘局** | 失去 `2 HP`（HP≤2 反灰）→ 獲得 1 件**已強化**隨機通用道具（滿包走溢出框） | 花費 `5 金` → 獲得 1 件未強化隨機通用道具（滿包走溢出框） |
| 2 | **沸騰的血池洗牌** | 失去 `2 HP` → `DeckPickerPanel` 自選最多 2 張未烙印牌貼【血契】 | 花費 `6 金` → 隨機替最多 2 張未烙印牌貼【鍍金】 |
| 3 | **盲眼裁縫的剪刀** | 免費，隨機永久移除最多 **4 張**牌（最少留 10 張） | 免費，`DeckPickerPanel` 自選永久移除最多 **2 張**牌（最少留 10 張） |
| 4 | **詭異的鏡面賭注** | 生命上限 `-1`（最低 2）→ 自選 1 張牌深拷貝永久加入牌庫（保留印記） | 獲得 `7 金`，下場戰鬥手牌庫暫時混入 2 張碎鏡廢牌 |
| 5 | **走私客的暗格** | 獲得 `12 金` ＋ 啟動【債主追殺】 | 展開背包清單指定交出 1 件道具換取 `6 金`（空包反灰） |
| 6 | **鴉片煙霧與幻覺** | 啟動【靈視】＋【致幻】 | 屏息穿過，回復 `2 HP` |
| 7 | **鏽蝕的斷頭台** | 牌庫盲抽 1 張：`≥ J` 得 `10 金`＋隨機強化 1 件道具（無可強化改 `+4 金`）；`≤ 10` 扣 `3 HP`（歸零進結算） | 安全拿走桌邊零錢，`+3 金` |
| 8 | **默哀的無名墓碑** | 免費獲得 1 件隨機通用道具（滿包走溢出框）＋ 下場敵方血量 `+2 HP` | 整理供品回復 `2 HP`（滿血改獲 `4 金`） |

---

## 7. 20 項成就系統（`AchievementManager`：15 公開 ＋ 5 隱藏）
- **儲存與顯示**：使用 `PlayerPrefs`（統一前綴 `BTS_Ach_`），支援 `ResetAll()` 與 Editor 選單 `Tools -> Holdem UI -> Reset Achievements`；隱藏成就未解鎖前統一顯示 `？？？` 與 `隱藏成就：等待發掘`。
- **UI 與解鎖佇列**：主選單 `成就殿堂` 開啟 2 欄捲動式 `AchievementsPanel`（`ScrollRect` 垂直捲動、`scrollSensitivity = 35`、`movementType = Clamped`、`RectMask2D` ＋ 2 欄 `GridLayoutGroup` ＋ `ContentSizeFitter`，開啟自動歸頂）；右上角 `AchievementToast_Banner`（`AchievementToastController`）以佇列依序滑出顯示同時觸發的多項成就。

| # | 成就 ID | 標題 | 類型 | 達成條件 |
| :-: | :--- | :--- | :---: | :--- |
| 1 | `clear_area1` | 破墨而出 | 公開 | 首次擊敗第 10 步完全體「墨」，通關染墨前廳。 |
| 2 | `royal_quads` | 天選牌型 | 公開 | 在開牌對決中打出「四條」或「同花順（含皇家同花順）」並獲勝。 |
| 3 | `raise_finisher` | 豪賭收官 | 公開 | 在「加注」狀態下打出致勝一擊，擊倒任一階段的「墨」。 |
| 4 | `one_hp_clutch` | 一息尚存 | 公開 | 在自身命火僅剩 1 HP 的狀態下贏得一場戰鬥。 |
| 5 | `master_cheater` | 老千本色 | 公開 | 單場戰鬥內使用至少 3 次道具並贏得該場對決。 |
| 6 | `full_hp_clear` | 滿火離席 | 公開 | 在自身命火維持滿血的狀態下，擊敗第 10 步完全體「墨」通關。 |
| 7 | `heavy_hitter` | 一擊摧火 | 公開 | 單手開牌對敵方造成 6 HP 以上傷害。 |
| 8 | `blind_gamble` | 盲目豪賭 | 公開 | 在玩家手牌與公牌中仍有至少 2 張沾墨牌未擦拭時直接開牌並獲勝。 |
| 9 | `flawless_bout` | 滴墨不沾 | 公開 | 單場戰鬥全程未損失任何命火並贏得勝利。 |
| 10 | `win_streak_3` | 連戰皆捷 | 公開 | 單場戰鬥內連續 3 手開牌獲勝（中途未落敗、平手或棄牌）。 |
| 11 | `tactical_fold` | 留火待燃 | 公開 | 單場戰鬥中曾「棄牌」止損，但最終仍贏得該場對決。 |
| 12 | `short_wheel` | 短牌捷徑 | 公開 | 在開牌對決中以短牌專屬最小順子 A-6-7-8-9 獲勝（`HandEvaluator.IsShortDeckWheel`）。 |
| 13 | `slim_deck` | 極簡千術 | 公開 | 將個人手牌堆精簡至 24 張以下並贏得一場戰鬥。 |
| 14 | `stamp_collector` | 秘紋加身 | 公開 | 單局內使個人手牌堆累積至少 8 張附帶烙印的牌。 |
| 15 | `high_roller_shop` | 黑市金主 | 公開 | 在單次地點停留中，於同一設施連續花錢續用至少 2 次（合計使用 3 次以上）。 |
| 16 | `keep_ink_cloth` | 殘墨不棄 | 隱藏 | 攜帶「墨的擦拭布」一路未曾丟棄，並擊敗第 10 步完全體「墨」。 |
| 17 | `royal_flush` | 皇家敕令 | 隱藏 | 在開牌對決中湊出同花色的 10-J-Q-K-A（`HandEvaluator.IsRoyalFlush`，排除 A-6-7-8-9）。 |
| 18 | `barehanded_ink` | 素手破墨 | 隱藏 | 單場 Boss 戰完全不使用任何道具，正面擊敗任一階段的「墨」。 |
| 19 | `high_card_win` | 空手入白刃 | 隱藏 | 僅憑「高牌」在開牌對決中正面擊敗對手。 |
| 20 | `untouchable_clear` | 燈火長明 | 隱藏 | 整局從第 1 步到第 10 步全程未承受任何戰鬥扣血，通關染墨前廳。 |

### 7.1 成就階梯稱號、4 款牌背主題與 100% 破牆台詞
- **階梯稱號與主選單視覺進化**（`CareerStats_Box` 外框同步變色）：
  - `0～4`（0%）：`初入前廳`（原暗金灰框）→ 預設解鎖 **`ClassicCrimson`（經典暗紅）**
  - `5～9`（25%）：`前廳常客`（冷暗銀 `#B8C4D4`）→ 解鎖 **`SilverVeil`（銀紋暗卡，紋章 `◆`）**
  - `10～19`（50%）：`改則老千`（鎏金色 `#D4A857`）→ 解鎖 **`InkArcana`（染墨秘紋，紋章 `墨`）**
  - `20`（100%）：`★ 稱號：莊家之上 ★`（皇家金 `#F5D276`、主選單《開牌之前》大標切為皇家燙金）→ 解鎖 **`RoyalDecree`（皇家敕令，紋章 `敕`）**，且第 1 步踏入「墨・初遇」時優先播放 100% 全成就專屬破牆台詞（不受 `BossIntroSeen` 限制）。
- **牌背切換與 3D 共用**：以 `BTS_SelectedCardBack` 保存選用樣式，透過 `AchievementManager.OnCardBackChanged` 即時同步至 `CardUI`（未來階段 6 `Card3D` 共用同一 `CardBackStyle` 列舉與色盤）；於 `AchievementsPanel` 下方 `CardBackSelector_Bar` 切換。
- **Editor Debug 測試選單**：`Tools -> Holdem UI -> Debug Achievements -> Unlock 25% / 50% / 100% / Reset All Achievements & Card Back`（支援 Play Mode 即時刷新 UI）。

### 7.2 打包展示與快捷鍵（`PresentationHotkeyController`）
- **主選單「離開遊戲」鈕（`Quit_Btn`）**：位於 `StartMenuPanel` 主按鈕群最下方（`y = -330`，深暗紅灰細框區隔）；Editor 模式下停止播放，獨立執行檔呼叫 `Application.Quit()`。
- **常駐熱鍵與新舊 Input System 雙相容**（右下角 `DemoToast_Text` 顯示 1.5 秒淡出微提示、`raycastTarget = false`）：
  - **`F11`（始終啟用）**：無邊框全螢幕（`FullScreenMode.FullScreenWindow`）與視窗模式（`1280x720`）切換。
  - **`F8`（受 `enableDemoHotkeys` 控制）**：戰鬥中補滿玩家命火、`+15 金` 並將敵方壓至 `1 HP`；地圖／地點中補滿命火並 `+20 金`。
  - **`F9`（受 `enableDemoHotkeys` 控制）**：安全收尾目前戰鬥／地點／彈窗與演出協程（若在主選單則初始化新局並跳過序章），補滿命火、`+20 金` 並安全補入「墨的擦拭布」，將第 1～9 步設為已通過並開啟地圖聚焦第 10 步終戰「墨」。
  - **`F10`（受 `enableDemoHotkeys` 控制）**：透過 `AchievementManager.DebugSetUnlockedCountForDemo` 靜默循環切換成就里程碑（`0 -> 5 (25%) -> 10 (50%) -> 20 (100%) -> 0`），不轟炸 Toast 通知並即時刷新主選單稱號、大標題燙金與成就／牌背面板。
  - **`Esc`（始終啟用）**：智慧分層快捷鍵——優先關閉開新局確認窗或大廳彈窗（成就殿堂／規則圖鑑）；次之於主選單有暫停牌局時直接恢復牌局；否則於局內呼叫 `PauseRunToLobby()`（受 `CanPauseToLobby()` 防呆保護）。

### 7.3 棄牌亮牌檢視、結算雙鈕與局內記憶體暫停（方案 B）
- **棄牌亮牌檢視（`GameManager.revealAllCardsOnFold = true`）**：玩家棄牌止損且仍存活時，鎖定操作並翻開敵方底牌與未公開公牌（暫時清墨遮罩），以 `HandEvaluator` 計算對手實際牌型並於大字結算橫幅顯示 `已棄牌止損（-1 HP）` 與 `對手實為：{牌型}`（點擊任意處關閉後進下一手）；純供檢視，絕不觸發開牌勝負傷害、開牌烙印或開牌限定成就。關閉該開關則維持快速棄牌。
- **結算畫面雙按鈕（`ResultPanel`）**：勝利與失敗畫面底部皆對稱並排 `[ 再來一局 ]`（`PlayAgain_Btn`）與 `[ 返回大廳 ]`（`ReturnToLobby_Btn`）。點擊返回大廳執行 `ReturnToLobby()`，安全停止所有協程、清空 `HasActiveRun` / `HasPausedRun`、關閉所有局內面板並切回主選單即時刷新 `CareerStats_Box`。
- **局內記憶體暫停與繼續牌局（方案 B）**：
  - `TopBar_HUD` 右側新增 `TopBarLobby_Btn`（`返回大廳`），點擊或按 `Esc` 經 `CanPauseToLobby()` 確認非演出／對話／結算／選牌／溢出期間後，快照隱藏所有局內面板（不清空任何局內資料）並切回主選單。
  - 暫停期間主選單最上方顯示暖金框 `[ 繼續牌局 ]`（`ContinueRun_Btn`），原開始鈕文字切換為 `開啟新局`（點擊先彈出 `ConfirmNewRun_Dialog` 防止誤覆蓋進度）；恢復牌局時自動同步玩家在大廳剛切換的最新牌背主題。

---

## 八、階段 6：3D 暗黑賭桌白盒場景架構（`feat/3d-table`）

### 8.1 URP 雙 Renderer 與獨立場景保護
- **分支策略**：於獨立分支 `feat/3d-table` 開發，完全不覆蓋或污染已封存的 `2d-final`；原 2D 場景 `Assets/Scenes/SampleScene.unity` 嚴格保持原狀。
- **URP 雙 Renderer（`Assets/Settings/UniversalRP.asset`）**：
  - Index `0`：`Renderer2D`（供 `SampleScene.unity` 使用）
  - Index `1`：`Holdem3D_Renderer`（`Assets/Settings/Holdem3D_Renderer.asset`，供 `SampleScene_3D.unity` 的 `Main Camera` 透過 `UniversalAdditionalCameraData.SetRenderer(1)` 指定使用）
- **建置工具**（[Table3DWhiteboxBuilder.cs](Assets/Scripts/Editor/Table3DWhiteboxBuilder.cs)、[Table3DBattleWiringTool.cs](Assets/Scripts/Editor/Table3DBattleWiringTool.cs)）：
  - `Tools -> Holdem 3D -> 1. Setup SampleScene_3D & Whitebox`：複製並開啟 `Assets/Scenes/SampleScene_3D.unity`、停用 `Global Light 2D`、設定透視鏡頭、重建 `Table3D_Root` 並自動綁定 `Table3DLayoutRef`。
  - `Tools -> Holdem 3D -> 2. Toggle 2D Canvas Preview (Edit Mode)`：Edit Mode 一鍵開關根 2D `Canvas`，便於檢視純 3D 賭桌構圖與 HUD 疊加效果。
  - `Tools -> Holdem 3D -> 3. Wire 3D Battle & Transparent HUD`：僅對 `SampleScene_3D.unity` 執行——隱藏白盒佔位板、於 9 個卡位建立實體雙面 `Card3D`、切換 `GameManager` 指向 `BattlePresenter3D`，並對戰鬥 HUD 進行透明防穿透瘦身。

### 8.2 3D 鏡頭、賭桌白盒、防過曝照明與錨點配置（`Table3D_Root`）
- **第一人稱透視鏡頭（`Main Camera`）**：`pos = (0.24, 1.84, -1.68)`、`rot = (37°, 0°, 0°)`、`FOV = 40°`、`Near = 0.05`、`Far = 40`、`SolidColor = #090C11`、`renderPostProcessing = true`，精算避開上緣 11% `TopBar_HUD`、右側 22% `BattleInspectorPanel` 與下緣 18% 操作列，讓三排 9 張牌具充裕呼吸間距。
- **賭桌與材質（`Assets/Materials/Table3D/`，皆為 `URP/Lit`）**：
  - 胡桃木外框 `2.36m × 1.56m`（桌面高度 `y = 0.78m`、`#1D1512`、Smoothness `0.32`）、防反光暗墨毛氈 `2.12m × 1.32m`（`#131B1D`、Smoothness `0.06`）、四根桌腳與外圍暗色地板／背景幕牆。
- **防過曝三點照明與輕量後製**：
  - 吊燈（`y = 2.45m`）＋朝下冷白 Spot Light（`#DDE9F7`、`spotAngle = 80°`、Intensity `7.2`、Soft Shadows，均勻照亮遠近三排且不泛白）；玩家側暖橘補光 Point Light（關閉陰影）；環境光 `AmbientMode.Flat` 設為 `#1E2734`。
  - Global `Volume` 使用 `Assets/Settings/Holdem3D_VolumeProfile.asset`（Bloom `Threshold 1.40 / Intensity 0.22` 防紙面泛白 ＋ Vignette `0.26`）。
- **結構化參照組件（`Table3DLayoutRef`）**：掛載於 `Table3D_Root`，以 `[SerializeField]` 綁定 `BossCardAnchors[2]`（`z = +0.46`，傾角 `14°`）、`CommunityCardAnchors[5]`（`z = -0.04`，傾角 `14°`）、`PlayerCardAnchors[2]`（`z = -0.58`，`0.85x` 縮放、傾角 `36°`）、`DeckAnchor`、`CandleAnchors[10]`（左右各 5 供步驟 21-A）、`BossPresenceAnchor`（供步驟 21-B）與燈光／鏡頭參照，零 `GameObject.Find`。

### 8.3 3D 實體卡牌、表現層與透明防穿透 HUD（步驟 20-B & 20-C）
- **`Card3D.cs`（完整實作 `ICardView`）**：
  - 實體尺寸 `0.21m × 0.30m × 0.006m`（低反光象牙紙白 `#ECE6DA`、Smoothness `0.08`），正反面採無 `GraphicRaycaster` 的 World Space Canvas（`±0.004m` 偏移杜絕 Z-Fighting，復用 `NotoSansTC-Regular SDF.asset` 繁中字型）。
  - 完整呈現點數花色、4 種烙印角標（血契／鍍金／重擊／暗眼）、正反雙面同步墨蝕覆蓋層（0 幀洩漏）、封蠟／追視鎖定／臨時複製標記與亮金／青藍四邊高亮框（懸停抬升 `+0.02m`、選取抬升 `+0.04m`）。
  - 於 `OnEnable` 訂閱 `AchievementManager.OnCardBackChanged` 支援 4 款成就牌背即時換裝；套用 `RoyalDecree` 時自動拉高 3D 背框材質 Metallic（`0.92`）與 Smoothness（`0.88`），翻牌經吊燈透出真實鎏金反光。
  - 實作 `PlayDealFrom(...)` 飛牌入場弧線與 `PlayFlipAnimation(...)` 180° 平滑拋翻動畫（含逾時防卡死）。
- **`BattlePresenter3D.cs`（完整實作 `IBattlePresenter`）**：
  - 100% 功能對齊 `BattlePresenter2D`（含 `IsBlockingInteraction`、`AbortAllPresentationsForDemo`、飛牌／翻牌／敵方能力／暗眼窺視／道具回饋／開牌懸念／共享全螢幕結算橫幅與棄牌亮牌檢視）。
  - `Update()` 內建雙道防穿透射線：第一道 `EventSystem.current.IsPointerOverGameObject()`；第二道檢查 `BattlePanel` 啟用且所有 17 個覆蓋／選牌／彈窗面板皆關閉；懸停 3D 卡牌即時連動右側 `BattleInspectorPanel`（嚴守未公開／沾墨防洩漏規則）。
- **透明戰鬥 HUD 瘦身**：停用 `BattlePanel` 與上／中／下三區整片背景 `Image`（`raycastTarget = false`），隱藏 9 張 2D `CardUI` 與 2D 頭像框；剩餘戰鬥 UI 收斂為緊貼四角的半透明深色玻璃框（`alpha = 0.72`），完全不遮擋 3D 牌桌亦不阻擋牌面點擊。

### 8.4 10 根實體命火蠟燭、加注光影聯動與敵方暗火（步驟 21-A）
- **效能硬性規範（內顯穩 60 FPS）**：20 根蠟燭／暗火**絕不各自掛載即時 Point Light**，全數以 `MaterialPropertyBlock` 驅動 `URP/Lit` HDR Emission（配合 Volume Bloom 門檻 `1.40`）＋ 單發（非 Looping）青煙／黑煙粒子；全場僅平滑調控既有的 `Overhead_SpotLight` 與 `PlayerEdge_WarmFillLight`（無陰影）。
- **`LifeFlameCandle3D.cs`（三態區分：`CandleVisualState`）**：
  - `Lit`：完整象牙燭身（`#CBBFA6`，`0.06m～0.10m` 參差高度）、燭芯與水滴狀 HDR 火苗——支援正常暖金橘搖曳（`HDR 1.85`）、加注血紅橘竄火（高度 `1.78x`、`HDR 2.85`）、1 HP 殘火危急劇烈閃爍（高度 `0.55x`）與回血平滑重燃。
  - `Extinguished`（目前血量不足但仍在 `maxHp` 內）：保留完整燭身與燭芯、隱藏火苗，由亮轉熄時單發青灰煙霧（`1.2s`），清楚傳達可於綠洲重燃。
  - `RemovedMaxHp`（索引超過目前 `maxHp`，祭壇／事件扣除生命上限）：保留深金屬燭台底座，將燭身壓扁成極矮焦黑殘蠟並隱藏燭芯與火苗，清楚區分「上限永久失去」與一般扣血。
- **`TableCandleSystem3D.cs` 與無侵入事件串接**：
  - `GameManager` 透過 `OnPlayerHealthChanged`、`OnEnemyHealthChanged`、`OnHandRaisedStateChanged` 三事件由 `BattlePresenter3D` 轉發至 `TableCandleSystem3D`（2D `SampleScene` 無訂閱者，零影響、零 NRE）。
  - 玩家 10 根蠟燭（左 5 右 5 依索引 `0..9` 由內向外對稱排列）扣血／扣上限時由外側往內側逐根熄滅冒煙，剩 1 血時內側第 0 根進入殘火危急態；加注時所有亮著蠟燭竄火、吊燈壓暗至 `0.78x`、玩家側暖橘光依剩餘比例與加注狀態變亮轉血紅橘。
  - 遠側 Boss 兩側對稱配置 10 根暗紫青色敵方「墨火暗燭」，依實際 `enemyMaxHp`（4 / 6 / 8 / 10）動態顯示對應根數，扣血由外側往內熄滅冒黑煙。
- **建置工具**（[Table3DCandleBuilderTool.cs](Assets/Scripts/Editor/Table3DCandleBuilderTool.cs)）：`Tools -> Holdem 3D -> 4. Setup Life Candles & Stake FX`（僅對 `SampleScene_3D.unity` 執行，材質存檔於 `Assets/Materials/Table3D/Candles/`，同步將 `DeckAnchor` 等比縮為 `0.21 × 0.045 × 0.30m` 薄疊移至右上方莊家側空位 `(0.80, 0.784, +0.44)`）。

### 8.5 1 HP 瀕死心跳演出、Boss「墨」3D 壓迫感與桌前道具擺件（步驟 21-B）
- **1 HP 瀕死心跳與「孤注一擲」演出**（[TableCandleSystem3D.cs](Assets/Scripts/3D/TableCandleSystem3D.cs)、[LifeFlameCandle3D.cs](Assets/Scripts/3D/LifeFlameCandle3D.cs)）：
  - **零資產汙染 Vignette 心跳**：執行期複製 `Holdem3D_VolumeProfile.asset` 為獨立實例（`OnDestroy` 自動還原並銷毀），1 HP 戰鬥中染成極暗血色（`#3A080C`）以「咚－咚」雙拍節奏在 `0.32～0.44` 間收縮；回血或離開戰鬥平滑復原預設值（`0.26`）。
  - **1 命加注孤注一擲**：1 HP 未加注維持 `0.55x` 劇烈閃爍殘火；1 HP 按下加注時最後一根孤火逆勢竄升為 `2.20x` 血紅狂焰（`HDR 3.20`），搭配 `PlayerEdge_WarmFillLight` 短暫血紅脈衝。
  - **吊燈電流閃爍與血量呼吸**：1 HP 戰鬥中主吊燈每隔 `2.5～4.5s` 短促輕閃（嚴格限於 `0.88x～1.0x` 不閃黑）；頂部 `PlayerHP_Text` 隨心跳微幅縮放（`1.0x～1.08x`），脫離立即復原。
- **Boss「墨」3D 暗影與「追視」眼球**（[BossInkPresence3D.cs](Assets/Scripts/3D/BossInkPresence3D.cs)）：
  - 建置於對面座位陰影處 `(0.00, 0.56, +0.86)`（雙眼投影 `v ≈ 0.86` 高於 Boss 牌、兜帽頂 `v ≈ 0.90` 低於 `TopBar_HUD`）；含濃黑兜帽肩影（`#07080B`）、4 條分段蠕動觸鬚、HDR 發光雙眼（零額外即時燈光）與菁英「墨眼監場」專屬中央單眼。
  - 依敵人與遭遇階段自動切換外觀（非戰鬥完全隱藏；墨 1 靜坐微亮低垂 → 墨 2 銳利冷紫觸鬚加快 → 墨 3 前傾放大 `1.12x` ＋ 慢速上升黑墨微粒；小怪／菁英自動區隔）。
  - 接通【追視】鎖定事件（`FocusOnCard(Transform)`）：雙眼平滑轉向死盯被鎖定 3D 卡牌，該牌同步亮起細微暗紫凝視外框；解除鎖定或結算後恢復游移盯視玩家。
- **`Card3D` 濃墨黑霧與驅散特效**：沾墨覆蓋升級為深濃暗墨（`#0B0912`）＋幽紫細框＋高對比「墨 / ?」，沾墨期間播放輕量上升黑霧粒子；清除墨汁時瞬間觸發橫向刷散黑墨微粒爆發與 `CanvasGroup` 0.3s 平滑淡出。
- **桌前 4 格迷你實體道具擺件**（[TableItemProps3D.cs](Assets/Scripts/3D/TableItemProps3D.cs)）：置於玩家手牌左側前桌沿 `(x = -0.58..-0.31, z = -0.68)`（空槽自動隱藏，內建 11 種低多邊形道具造型），透過 `BattlePresenter3D` 雙道防穿透射線與左下 2D 道具欄雙向連動右側 `BattleInspectorPanel` 情報與點擊使用。
- **建置工具**（[Table3DBossAndFxBuilderTool.cs](Assets/Scripts/Editor/Table3DBossAndFxBuilderTool.cs)）：`Tools -> Holdem 3D -> 5. Setup Boss Ink Presence & 1HP FX`（僅對 `SampleScene_3D.unity` 執行，材質存檔於 `Assets/Materials/Table3D/BossInk/` 與 `Props/`）。

### 8.6 電影運鏡、完整暗房天花板吊燈與 13 造型雙向道具擺件（階段 7 視覺升級）
- **31° 放緩鏡頭與 Boss 輪廓凸顯**：
  - `Main Camera` 基準機位調為 `pos = (0.24, 1.66, -1.80)`、`rot = (31°, 0°, 0°)`；Boss 與公牌傾角微調為 `20°`，玩家手牌維持 `38°`。
  - `BossPresenceAnchor` 抬高至 `(0.00, 0.64, +0.86)`，兜帽肩部套用冷藍灰微反差材質（`#161D28`），頭肩與發光雙眼完整高於遠側 Boss 牌且不碰頂部 `TopBar_HUD`。
- **完整暗房、天花板橫樑與微晃吊燈**（[PendantLampSway3D.cs](Assets/Scripts/3D/PendantLampSway3D.cs)）：
  - 四面暗石／深木牆壁、6 根暗柱、天花板（`y = 3.14m`）與 3 根橫樑（`y = 3.00m`，材質存檔 `Assets/Materials/Table3D/Room/`，全部關閉陰影投射省效能），抬頭環顧絕不露空。
  - 既有吊燈與 `Overhead_SpotLight` 掛入天花板鐵鏈樞紐 `PendantLamp_SwayPivot`，以 `±1.2°` 極低頻微擺帶出桌面光圈呼吸感（新增即時燈光數 = `0`）。
- **受限電影運鏡控制器**（[Table3DCameraController.cs](Assets/Scripts/3D/Table3DCameraController.cs)，新舊 Input System 雙相容，僅在戰鬥且無覆蓋面板時運作）：
  - 常駐滑鼠微視差（`Yaw ±3.5°`、`Pitch ±2°`、`位移 ±0.03m`）。
  - 按住**滑鼠右鍵或 `W` 鍵**平滑抬頭環顧（`Pitch -24°`、`Yaw ±14°`，放開約 `0.35s` 回正），期間自動暫停 `BattlePresenter3D` 3D 射線防誤觸；左下角顯示不擋點擊的淡灰提示 `按住右鍵 / W 抬頭環顧`。
  - 戰鬥關鍵微運鏡：`PlayShowdownFocus(isCrit)`（開牌微推 `0.12m`＋暴擊 `0.18s` 震鏡）、`PlayDamageShake`（扣血震鏡）、`PlayBossGlance`（Boss 能力微抬頭 `5°` / `0.35s`）。
- **13 造型桌前道具擺件與 2D 雙向聯動**（[TableItemProps3D.cs](Assets/Scripts/3D/TableItemProps3D.cs)）：
  - 依實際背包 13 種 `ItemType` 動態顯示對應低多邊形幾何造型與色系（空槽嚴格 `SetActive(false)` 隱藏）；2D 按鈕懸停同步抬升 `+0.035m`、緩慢旋轉並亮金環；3D 擺件懸停同步高亮左下對應 2D 按鈕與右側 `BattleInspectorPanel`；道具消耗時播 `0.25s` 上浮縮小動畫。
- **建置工具（已整併為精簡雙選單）**（[Table3DMasterSetupTool.cs](Assets/Scripts/Editor/Table3DMasterSetupTool.cs)）：
  - `Tools -> Holdem 3D -> 1. Rebuild & Sync SampleScene_3D (All-in-One)`：清除 Missing Script → 還原 v2.0 UI → 依序建置完整 3D 牌桌、透明 HUD、10 根命火蠟燭、Boss「墨」、31°/-45° 運鏡與假體積光錐、2×2 桌前道具與場外 3D 圖鑑展示台（嚴格僅對 `SampleScene_3D.unity` 執行）。
  - `Tools -> Holdem 3D -> 2. Validate Scene & Missing Scripts`：掃描並清理 Missing Script，遍歷全部 13 種 `ItemType` 驗證 `ItemProp3DFactory` 專屬造型（`isFallback == false`）、材質齊全度與 `ItemPreviewStudio3D`／場景綁定完整性。

### 階段 6/7 補充：共用 3D 道具工廠與大廳「道具圖鑑」3D 旋轉展示台
- **共用幾何工廠**（[ItemProp3DFactory.cs](Assets/Scripts/3D/ItemProp3DFactory.cs)）：戰鬥牌桌（[TableItemProps3D.cs](Assets/Scripts/3D/TableItemProps3D.cs) ＋ 獨立單格腳本 [TableItemPropSlot3D.cs](Assets/Scripts/3D/TableItemPropSlot3D.cs)）與大廳圖鑑展示台 100% 共用同一套 13 種低多邊形模型與 `Assets/Materials/Table3D/Props/` 材質；未對應 ID 明確回傳 `isFallback = true`。
- **場外旋轉展示台**（[ItemPreviewStudio3D.cs](Assets/Scripts/3D/ItemPreviewStudio3D.cs) ＋ [ItemPreviewDragHandler.cs](Assets/Scripts/UI/ItemPreviewDragHandler.cs)）：
  - 置於 `Table3D_Root` 下遠離牌桌座標 `(0, -40, 0)`，使用 `512×512` `Assets/Settings/ItemPreview_RT.renderTexture`、`ItemPreviewCamera`（`FOV = 32°`、`farClipPlane = 8m`、`SetRenderer(1)` 指向 `Holdem3D_Renderer`）與 1 盞無陰影近距局部燈光。
  - **零戰鬥開銷保護**：預設停用；僅開啟「道具圖鑑」分頁時啟用攝影機與局部燈光，切換分頁、關閉彈窗或進入戰鬥時立刻停用；2D 場景（`SampleScene.unity`）無展示台時自動退回純文字圖鑑清單、絕不報錯。
  - 支援 `32°/秒` 自動旋轉、滑鼠於預覽窗自由拖曳 360° 檢視，以及角落即時模型防呆標籤（異常時亮紅字 `⚠ 未對應 3D 模型`）。
