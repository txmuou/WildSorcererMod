using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using WildSorcererMod.WildSorcererModCode.Cards;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Debug;

/// <summary>
/// 狂野术士内置 F9 悬浮调试面板：
/// 默认完全隐藏、零第三方冲突、不修改初始牌组；发布前将 Enabled 设为 false 或移除本文件即可。
/// </summary>
public static class WildSorcererDebugPanel
{
#if DEBUG
    public static bool Enabled = true;
#else
    public static bool Enabled = false;
#endif

    private static CanvasLayer? _layer;
    private static PanelContainer? _panel;
    private static bool _isDragging;
    private static Vector2 _dragOffset;
    private static LineEdit? _searchBox;
    private static CheckBox? _upgradeCheck;
    private static VBoxContainer? _cardListContainer;
    private static Label? _statusLabel;
    private static CardRarity? _rarityFilter;
    private static OptionButton? _eventSelector;
    private static List<EventModel> _modEvents = [];

    public static void Toggle()
    {
        if (!Enabled) return;

        if (_layer == null || !GodotObject.IsInstanceValid(_layer))
        {
            BuildUi();
        }

        if (_layer == null) return;

        _layer.Visible = !_layer.Visible;
        if (_layer.Visible)
        {
            _isDragging = false;
            ClampPanelToViewport();
            RefreshEventList();
            RefreshCardList();
            UpdateStatus("就绪（点击面板外可正常打牌）");
        }
        else
        {
            _isDragging = false;
        }
    }

    private static Vector2 GetViewportSize()
    {
        return (Engine.GetMainLoop() as SceneTree)?.Root?.GetVisibleRect().Size ?? new Vector2(1920f, 1080f);
    }

    private static void ClampPanelToViewport()
    {
        if (_panel == null || !GodotObject.IsInstanceValid(_panel)) return;

        var vpSize = GetViewportSize();
        var maxW = Math.Max(320f, vpSize.X - 24f);
        var maxH = Math.Max(300f, vpSize.Y - 24f);
        var targetW = Math.Min(390f, maxW);
        var targetH = Math.Clamp(_panel.Size.Y > 10f ? _panel.Size.Y : vpSize.Y - 64f, 360f, Math.Min(640f, maxH));
        _panel.Size = new Vector2(targetW, targetH);

        var maxX = Math.Max(0f, vpSize.X - _panel.Size.X);
        var maxY = Math.Max(0f, vpSize.Y - _panel.Size.Y);
        _panel.Position = new Vector2(
            Math.Clamp(_panel.Position.X, 0f, maxX),
            Math.Clamp(_panel.Position.Y, 0f, maxY));
    }

    private static void BuildUi()
    {
        var root = (Engine.GetMainLoop() as SceneTree)?.Root;
        if (root == null) return;

        var layer = new CanvasLayer
        {
            Layer = 110,
            Visible = false
        };

        // 停靠右侧的可拖动悬浮窗，不拦截面板外区域的鼠标点击，方便边看边打牌
        var vpSize = GetViewportSize();
        var initHeight = Math.Clamp(vpSize.Y - 64f, 360f, Math.Min(640f, Math.Max(360f, vpSize.Y - 24f)));
        var initWidth = Math.Min(390f, Math.Max(320f, vpSize.X - 24f));
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(320f, 300f),
            Size = new Vector2(initWidth, initHeight),
            Position = new Vector2(
                Math.Max(12f, vpSize.X - initWidth - 16f),
                Math.Max(12f, (vpSize.Y - initHeight) * 0.5f)),
            ClipContents = true
        };
        _panel = panel;

        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("150e24eb"),
            BorderColor = new Color("b84dff"),
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 12,
            ContentMarginBottom = 12
        });
        layer.AddChild(panel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rootVBox);

        // 顶部标题栏（支持左键按住拖动窗口）
        var headerRow = new HBoxContainer();
        rootVBox.AddChild(headerRow);

        var dragHandle = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Move
        };
        dragHandle.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        dragHandle.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (mb.Pressed)
                {
                    _isDragging = true;
                    _dragOffset = panel.GetGlobalMousePosition() - panel.Position;
                }
                else
                {
                    _isDragging = false;
                }
            }
            else if (ev is InputEventMouseMotion && _isDragging)
            {
                panel.Position = panel.GetGlobalMousePosition() - _dragOffset;
                ClampPanelToViewport();
            }
        };
        headerRow.AddChild(dragHandle);

        var title = new Label
        {
            Text = "狂野术士调试台 [F9] (可拖动)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        title.AddThemeFontSizeOverride("font_size", 19);
        title.AddThemeColorOverride("font_color", new Color("e7b8ff"));
        dragHandle.AddChild(title);

        var closeBtn = new Button
        {
            Text = " × ",
            CustomMinimumSize = new Vector2(34f, 30f)
        };
        closeBtn.Pressed += () =>
        {
            _isDragging = false;
            if (_layer != null && GodotObject.IsInstanceValid(_layer))
            {
                _layer.Visible = false;
            }
        };
        headerRow.AddChild(closeBtn);

        // 快捷操作区
        AddQuickButtonRow(rootVBox,
        [
            ("生成熵变牌", () => RunSafeCombatAsync(SpawnEntropicAsync)),
            ("连抽3熵变", () => RunSafeCombatAsync(SpawnThreeEntropicAsync)),
            ("触发狂野", () => RunSafeCombatAsync(TriggerWildAsync)),
            ("挖掘遗物", () => RunSafeCombatAsync(ExcavateRelicAsync))
        ]);

        AddQuickButtonRow(rootVBox,
        [
            ("环位回满", () => RunSafeCombatAsync(RefillSlotsAsync)),
            ("能量 +5", () => RunSafeCombatAsync(GainEnergyAsync)),
            ("抽 3 张", () => RunSafeCombatAsync(DrawThreeAsync))
        ]);

        AddQuickButtonRow(rootVBox,
        [
            ("魅力 +10", () => RunSafeCombatAsync(GainCharismaAsync)),
            ("全敌+20魅惑", () => RunSafeCombatAsync(CharmAllEnemiesAsync)),
            ("回满血", () => RunSafeRunAsync(HealFullAsync)),
            ("秒杀全敌", () => RunSafeCombatAsync(KillAllEnemiesAsync))
        ]);

        // 自定义事件跳转测试行
        var eventRow = new HBoxContainer();
        eventRow.AddThemeConstantOverride("separation", 6);
        rootVBox.AddChild(eventRow);

        _eventSelector = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f)
        };
        _eventSelector.AddThemeFontSizeOverride("font_size", 13);
        eventRow.AddChild(_eventSelector);

        var jumpEventBtn = new Button
        {
            Text = "跳转事件",
            CustomMinimumSize = new Vector2(92f, 32f)
        };
        jumpEventBtn.AddThemeFontSizeOverride("font_size", 14);
        jumpEventBtn.Pressed += () => RunSafeRunAsync(JumpToSelectedEventAsync);
        eventRow.AddChild(jumpEventBtn);

        // 分隔线
        rootVBox.AddChild(new HSeparator());

        // 搜卡栏 + 升级勾选
        var searchRow = new HBoxContainer();
        searchRow.AddThemeConstantOverride("separation", 6);
        rootVBox.AddChild(searchRow);

        _searchBox = new LineEdit
        {
            PlaceholderText = "搜索卡名或英文ID...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        _searchBox.TextChanged += _ => RefreshCardList();
        searchRow.AddChild(_searchBox);

        _upgradeCheck = new CheckBox
        {
            Text = "升级版(+)"
        };
        searchRow.AddChild(_upgradeCheck);

        // 稀有度筛选条
        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", 4);
        rootVBox.AddChild(filterRow);

        (string Text, CardRarity? Rarity)[] filters =
        [
            ("全部", null),
            ("基础", CardRarity.Basic),
            ("普通", CardRarity.Common),
            ("罕见", CardRarity.Uncommon),
            ("稀有", CardRarity.Rare),
            ("先古", CardRarity.Ancient)
        ];
        foreach (var (text, rarity) in filters)
        {
            var rVal = rarity;
            var btn = new Button
            {
                Text = text,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.Pressed += () =>
            {
                _rarityFilter = rVal;
                RefreshCardList();
            };
            filterRow.AddChild(btn);
        }

        // 卡牌滚动列表
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0f, 120f),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _cardListContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _cardListContainer.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_cardListContainer);

        // 底部状态提示栏
        _statusLabel = new Label
        {
            Text = "就绪",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        _statusLabel.AddThemeColorOverride("font_color", new Color("b9a8d8"));
        rootVBox.AddChild(_statusLabel);

        root.AddChild(layer);
        _layer = layer;
    }

    private static void AddQuickButtonRow(VBoxContainer parent, (string Label, Action Handler)[] items)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        foreach (var (text, handler) in items)
        {
            var action = handler;
            var btn = new Button
            {
                Text = text,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 32f)
            };
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.Pressed += action;
            row.AddChild(btn);
        }
    }

    private static void RefreshCardList()
    {
        if (_cardListContainer == null) return;

        foreach (Node child in _cardListContainer.GetChildren())
        {
            child.QueueFree();
        }

        CardPoolModel pool;
        try
        {
            pool = ModelDb.CardPool<WildSorcererCardPool>();
        }
        catch (Exception ex)
        {
            UpdateStatus($"卡池尚未初始化：{ex.Message}");
            return;
        }

        var query = (_searchBox?.Text ?? string.Empty).Trim();
        CardModel[] extraKarsusCards =
        [
            ModelDb.Card<Cards.ForbiddenReagents>(),
            ModelDb.Card<Cards.TarrasqueGizzard>(),
            ModelDb.Card<Cards.GoldDragonPituitary>(),
            ModelDb.Card<Cards.LichBlood>(),
            ModelDb.Card<Cards.KarsussAvatar>(),
            ModelDb.Card<Cards.WeaveRift>()
        ];

        var cards = pool.AllCards
            .Where(c => c.Rarity != CardRarity.Token)
            .Concat(_rarityFilter.HasValue ? Enumerable.Empty<CardModel>() : extraKarsusCards)
            .Where(c => !_rarityFilter.HasValue || c.Rarity == _rarityFilter.Value)
            .Where(c => string.IsNullOrEmpty(query)
                || c.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || c.Id.Entry.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => RarityOrder(c.Rarity))
            .ThenBy(c => c.Title, StringComparer.CurrentCulture);

        foreach (var canonical in cards)
        {
            var cardRef = canonical;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);

            var nameLbl = new Label
            {
                Text = $"{cardRef.Title}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                ClipText = true
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 14);
            nameLbl.AddThemeColorOverride("font_color", RarityColor(cardRef.Rarity));
            row.AddChild(nameLbl);

            var handBtn = new Button
            {
                Text = "+手牌",
                CustomMinimumSize = new Vector2(62f, 28f)
            };
            handBtn.AddThemeFontSizeOverride("font_size", 13);
            handBtn.Pressed += () => RunSafeCombatAsync((ctx, _, combat, player) => AddCardToHandAsync(cardRef, combat, player, ctx));
            row.AddChild(handBtn);

            var deckBtn = new Button
            {
                Text = "+牌组",
                CustomMinimumSize = new Vector2(62f, 28f)
            };
            deckBtn.AddThemeFontSizeOverride("font_size", 13);
            deckBtn.Pressed += () => RunSafeRunAsync((runState, player) => AddCardToDeckAsync(cardRef, runState, player));
            row.AddChild(deckBtn);

            _cardListContainer.AddChild(row);
        }
    }

    private static int RarityOrder(CardRarity rarity) => rarity switch
    {
        CardRarity.Basic => 0,
        CardRarity.Common => 1,
        CardRarity.Uncommon => 2,
        CardRarity.Rare => 3,
        _ => 4
    };

    private static Color RarityColor(CardRarity rarity) => rarity switch
    {
        CardRarity.Common => new Color("f0ecff"),
        CardRarity.Uncommon => new Color("74c7ff"),
        CardRarity.Rare => new Color("ffd166"),
        CardRarity.Ancient => new Color("64ffda"),
        _ => new Color("c2b5d6")
    };

    private static void UpdateStatus(string text)
    {
        if (_statusLabel != null && GodotObject.IsInstanceValid(_statusLabel))
        {
            _statusLabel.Text = text;
        }
    }

    private static (RunState? RunState, CombatState? CombatState, Player? Player) GetContext()
    {
        if (!RunManager.Instance.IsInProgress) return (null, null, null);

        var runState = RunManager.Instance.DebugOnlyGetState();
        var player = runState?.Players.FirstOrDefault(p => p.Character is WildSorcerer)
            ?? runState?.Players.FirstOrDefault();

        CombatState? combat = null;
        if (CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding)
        {
            combat = CombatManager.Instance.DebugOnlyGetState();
        }

        return (runState, combat, player);
    }

    private static async void RunSafeCombatAsync(
        Func<PlayerChoiceContext, RunState, CombatState, Player, Task> action)
    {
        try
        {
            var (runState, combat, player) = GetContext();
            if (runState == null || player == null)
            {
                UpdateStatus("请先进入一局游戏后再操作");
                return;
            }
            if (combat == null)
            {
                UpdateStatus("该操作需要在战斗中使用");
                return;
            }

            await action(new BlockingPlayerChoiceContext(), runState, combat, player);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"[DebugPanel] Action failed: {ex}");
            UpdateStatus($"执行出错：{ex.Message}");
        }
    }

    private static async void RunSafeRunAsync(Func<RunState, Player, Task> action)
    {
        try
        {
            var (runState, _, player) = GetContext();
            if (runState == null || player == null)
            {
                UpdateStatus("请先进入一局游戏后再操作");
                return;
            }

            await action(runState, player);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"[DebugPanel] Run action failed: {ex}");
            UpdateStatus($"执行出错：{ex.Message}");
        }
    }

    private static bool WantUpgraded => _upgradeCheck?.ButtonPressed == true;

    private static async Task SpawnEntropicAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState combat,
        Player player)
    {
        var card = combat.CreateCard<EntropicStitch>(player);
        card.RollRadicalBuild(player);
        if (WantUpgraded && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        UpdateStatus($"已生成熵变牌：{card.Title}");
    }

    private static async Task SpawnThreeEntropicAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState combat,
        Player player)
    {
        for (var i = 0; i < 3; i++)
        {
            var card = combat.CreateCard<EntropicStitch>(player);
            card.RollRadicalBuild(player);
            if (WantUpgraded && card.IsUpgradable)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.None);
            }
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }

        UpdateStatus("已将 3 张随机熵变牌加入手牌");
    }

    private static async Task TriggerWildAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState _combat,
        Player player)
    {
        await WildMagicSurge.TriggerOrQueueAsync(ctx, player);
        UpdateStatus("已触发狂野魔法浪涌");
    }

    private static async Task ExcavateRelicAsync(
        PlayerChoiceContext _,
        RunState _r,
        CombatState _c,
        Player player)
    {
        var relic = await CombatTemporaryRelics.ExcavateAsync(player);
        UpdateStatus(relic != null
            ? $"已挖掘本战临时遗物：{relic.Title.GetFormattedText()}"
            : "白名单遗物已全部持有，无可挖掘遗物");
    }

    private static Task RefillSlotsAsync(
        PlayerChoiceContext _,
        RunState _r,
        CombatState _c,
        Player player)
    {
        if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots))
        {
            var delta = slots.EffectiveMaxSlots - slots.Amount;
            if (delta > 0) slots.ModifyAmount(delta);
            UpdateStatus($"环位已回满（{slots.Amount}/{slots.EffectiveMaxSlots}）");
        }
        else
        {
            UpdateStatus("当前无环位资源");
        }
        return Task.CompletedTask;
    }

    private static async Task GainEnergyAsync(
        PlayerChoiceContext _,
        RunState _r,
        CombatState _c,
        Player player)
    {
        await PlayerCmd.GainEnergy(5m, player);
        UpdateStatus("已获得 5 点能量");
    }

    private static async Task DrawThreeAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState _c,
        Player player)
    {
        await CardPileCmd.Draw(ctx, 3m, player);
        UpdateStatus("已抽 3 张牌");
    }

    private static async Task GainCharismaAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState _c,
        Player player)
    {
        await PowerCmd.Apply<CharismaPower>(ctx, player.Creature, 10m, player.Creature, null);
        UpdateStatus("已获得 10 点魅力");
    }

    private static async Task CharmAllEnemiesAsync(
        PlayerChoiceContext ctx,
        RunState _,
        CombatState combat,
        Player player)
    {
        foreach (var enemy in combat.HittableEnemies.ToList())
        {
            if (enemy.IsAlive)
            {
                await CharmPower.ApplyCharmAsync(ctx, enemy, 20m, player.Creature, null);
            }
        }
        UpdateStatus("已给予所有敌人 20 点魅惑");
    }

    private static async Task HealFullAsync(RunState _, Player player)
    {
        var missing = player.Creature.MaxHp - player.Creature.CurrentHp;
        if (missing > 0)
        {
            await CreatureCmd.Heal(player.Creature, missing);
            UpdateStatus($"已回复 {missing} 点生命至满血");
        }
        else
        {
            UpdateStatus("当前已是满血");
        }
    }

    private static async Task KillAllEnemiesAsync(
        PlayerChoiceContext _,
        RunState _r,
        CombatState combat,
        Player _p)
    {
        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        foreach (var enemy in enemies)
        {
            if (enemy.IsAlive)
            {
                await CreatureCmd.Kill(enemy, force: false);
            }
        }
        UpdateStatus($"已秒杀 {enemies.Count} 名敌人");
    }

    private static async Task AddCardToHandAsync(
        CardModel canonical,
        CombatState combat,
        Player player,
        PlayerChoiceContext _)
    {
        var card = combat.CreateCard(canonical, player);
        if (WantUpgraded && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        UpdateStatus($"已加入手牌：{card.Title}");
    }

    private static async Task AddCardToDeckAsync(
        CardModel canonical,
        RunState runState,
        Player player)
    {
        var card = runState.CreateCard(canonical, player);
        if (WantUpgraded && card.IsUpgradable)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.None);
        }

        await CardPileCmd.Add(card, PileType.Deck);
        UpdateStatus($"已加入牌组：{card.Title}");
    }

    private static void RefreshEventList()
    {
        if (_eventSelector == null || !GodotObject.IsInstanceValid(_eventSelector)) return;

        _eventSelector.Clear();
        try
        {
            _modEvents = ModelDb.AllEvents
                .Where(e => e.GetType().Assembly == typeof(WildSorcerer).Assembly)
                .OrderBy(e => e.Id.Entry, StringComparer.Ordinal)
                .ToList();
        }
        catch
        {
            _modEvents = [];
        }

        if (_modEvents.Count == 0)
        {
            _eventSelector.AddItem("无自定义事件");
            _eventSelector.SetItemDisabled(0, true);
            return;
        }

        foreach (var ev in _modEvents)
        {
            string title;
            try
            {
                title = ev.Title.GetFormattedText();
            }
            catch
            {
                title = ev.Id.Entry;
            }
            _eventSelector.AddItem($"{title} ({ev.Id.Entry})");
        }
    }

    private static async Task JumpToSelectedEventAsync(RunState _, Player player)
    {
        if (_eventSelector == null || _eventSelector.Selected < 0 || _eventSelector.Selected >= _modEvents.Count)
        {
            UpdateStatus("当前没有可跳转的自定义事件");
            return;
        }

        var eventModel = _modEvents[_eventSelector.Selected];
        var mapPointType = eventModel is AncientEventModel ? MapPointType.Ancient : MapPointType.Unknown;

        _isDragging = false;
        if (_layer != null && GodotObject.IsInstanceValid(_layer))
        {
            _layer.Visible = false;
        }

        await RunManager.Instance.EnterRoomDebug(RoomType.Event, mapPointType, eventModel, showTransition: false);
        UpdateStatus($"已跳转至事件：{eventModel.Title.GetFormattedText()}");
    }
}

/// <summary>
/// 监听 F9 按键以呼出或隐藏内置调试面板。
/// </summary>
[HarmonyPatch(typeof(NGame), nameof(NGame._Input))]
internal static class WildSorcererDebugHotkeyPatch
{
    [HarmonyPostfix]
    private static void Postfix(NGame __instance, InputEvent inputEvent)
    {
        if (!WildSorcererDebugPanel.Enabled) return;

        if (inputEvent is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F9 })
        {
            WildSorcererDebugPanel.Toggle();
            __instance.GetViewport()?.SetInputAsHandled();
        }
    }
}
