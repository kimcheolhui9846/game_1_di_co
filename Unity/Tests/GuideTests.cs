using System;
using System.Linq;
using Reorder;

internal static class GuideTests
{
    public static void Run()
    {
        Route(Outcome.Loss, Move.Pass, Move.Observe);
        Route(Outcome.Loss, Move.Pass, Move.Attack);
        foreach (Move opener in new[] { Move.Delay, Move.Bypass })
        {
            Route(Outcome.Win, opener, Move.Observe, Move.Suppress);
            Route(Outcome.Loss, opener, Move.Observe, Move.Attack);
            Route(Outcome.Loss, opener, Move.Attack, Move.Attack);
        }

        TogglePreservesPreviewAndPreference();
        ExcludeMenusAndAlternateModes();
        TacticalTogglePreservesPreview();
        TacticalPreferenceSurvivesRetryAndMenus();
        TacticalPreferenceSurvivesAdvancement();
        Console.WriteLine("PASS first-play guide: 8 OP01 routes, previews and warnings, toggle and retry, menu and alternate-mode guards");
        Console.WriteLine("PASS tactical hints: session default, preview isolation, retry, menus, training and advancement");
    }

    private static void Route(Outcome outcome, params Move[] moves)
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        Launch(menu, 0);
        Mission game = menu.Game;
        int oldRevision = game.Revision;
        game.Restart();

        foreach (Move move in moves)
        {
            int step = game.History.Count + 1;
            string context = string.Join(" / ", moves) + " at step " + step;
            bool noRecovery = step == 2 && moves[0] == Move.Pass || step == 3 && moves[1] == Move.Attack;
            string idle = Hint(guide, step, noRecovery, context);
            if (noRecovery)
            {
                string[] terms = step == 2 ? new[] { "워든", "명령 확정" } : new[] { "관측", "공격 후" };
                Check(terms.All(idle.Contains) && idle.Contains("결과") && idle.Contains("재도전"),
                    context + " explains the missed prerequisite and how to reach the result and retry");
            }
            else
            {
                string[] terms = step == 1 ? new[] { "1~3", "레이븐", "워든", "미리" }
                    : step == 2 ? new[] { "관측", "제압" } : new[] { "제압", "폐쇄" };
                Check(terms.All(idle.Contains), context + " teaches the relevant mechanic");
            }

            Check(game.Pick(move), context + " selects its preview");
            string preview = Hint(guide, step, noRecovery || move == Move.Pass || move == Move.Attack, context);
            Check((idle == preview) == noRecovery, context + " keeps the failure warning or shows specific feedback");
            Check(!game.Commit(move, oldRevision) && game.Selected == move && guide.Text == preview,
                context + " a stale commit preserves the selection and its guidance");
            CheckPreviewText(step, move, preview, noRecovery);

            game.Cancel();
            Check(guide.Text == idle && guide.Warning == noRecovery, context + " cancel restores idle guidance");
            Check(game.Pick(move), context + " can pick again after cancel");
            Move invalid = step switch
            {
                1 => Move.Attack,
                2 => Move.Suppress,
                3 when noRecovery => Move.Suppress,
                _ => Move.Observe
            };
            Check(!game.Pick(invalid) && game.Selected == Move.None && guide.Text == idle && guide.Warning == noRecovery,
                context + " an invalid pick clears the preview and restores idle guidance");
            Confirm(game, guide, move);
        }

        Check(game.Result == outcome, "route reaches the expected outcome");
        CheckHidden(guide, outcome == Outcome.Loss, "OP01 result");
        CheckTacticalUnavailable(guide, true, "OP01 result with tactical hints enabled");
        game.Restart();
        Check(guide.Available && guide.Enabled == (outcome == Outcome.Loss)
            && guide.Step == (outcome == Outcome.Loss ? 1 : 0), "retry preserves the preference after either result");
        if (outcome == Outcome.Win)
        {
            guide.Toggle();
            Hint(guide, 1, false, "guide can be re-enabled after its automatic shutoff");
        }
    }

    private static void CheckPreviewText(int step, Move move, string text, bool noRecovery)
    {
        if (noRecovery)
            return;

        string[] terms = move switch
        {
            Move.Delay => new[] { "워든", "3→4", "확정", "1회" },
            Move.Bypass => new[] { "레이븐", "4→3", "확정", "1회" },
            Move.Pass => new[] { "워든", "레이븐", "먼저" },
            Move.Observe => new[] { "관측", "확정", "제압" },
            Move.Attack => new[] { "공격", step == 2 ? "제압할 수 없" : "폐쇄를 막을 수 없" },
            Move.Suppress => new[] { "제압", "확정", "폐쇄" },
            _ => throw new InvalidOperationException("Unexpected move " + move)
        };
        Check(terms.All(text.Contains), "preview explains " + move);
    }

    private static void TogglePreservesPreviewAndPreference()
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        Launch(menu, 0);
        Mission game = menu.Game;
        Check(game.Pick(Move.Bypass), "preview Bypass before toggling");
        int revision = game.Revision;
        string preview = guide.Text;
        guide.Toggle();
        Check(guide.Available && !guide.Enabled && guide.Step == 0 && !guide.Warning && guide.Text == "",
            "turning guidance off hides the hint");
        Check(game.Revision == revision && game.Selected == Move.Bypass && game.Target == Actor.Raven
            && game.Charge == 1 && game.History.Count == 0, "toggling leaves the pending preview and mission intact");
        guide.Toggle();
        Check(guide.Enabled && guide.Text == preview, "turning guidance back on restores the active preview hint");
        guide.Toggle();
        Confirm(game, guide, Move.Pass);
        Confirm(game, guide, Move.Attack);
        CheckHidden(guide, false, "loss with guidance manually disabled");
        game.Restart();
        Check(guide.Available && !guide.Enabled && guide.Step == 0, "retry preserves manual shutoff");
        Check(menu.ReturnToMenu(), "return to selector after retry");
        CheckHidden(guide, false, "selector with manual shutoff");
        Check(menu.Launch() && guide.Available && !guide.Enabled, "relaunch preserves manual shutoff");
    }

    private static void ExcludeMenusAndAlternateModes()
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        CheckHidden(guide, true, "Start");
        Check(menu.Start(), "opens the selector");
        CheckHidden(guide, true, "selector");

        for (int index = 1; index <= 2; index++)
        {
            Check(menu.Select(index) && menu.Launch(), "launch alternate mode " + index);
            Mission game = menu.Game;
            CheckHidden(guide, true, "alternate mode opening " + index);
            if (index == 1)
            {
                Confirm(game, guide, Move.Delay);
                Confirm(game, guide, Move.Attack);
                Confirm(game, guide, Move.Attack);
                Check(game.Current == Actor.Lucid && !game.ShieldUp, "OP02 reaches phase II");
                CheckHidden(guide, true, "OP02 phase II opening");
            }

            Confirm(game, guide, Move.Bypass);
            Confirm(game, guide, Move.Observe);
            CheckHidden(guide, true, "alternate mode reaches an unlocked suppression turn " + index);
            Confirm(game, guide, Move.Suppress);
            Check(game.Result == Outcome.Win, "alternate mode wins " + index);
            CheckHidden(guide, true, "alternate mode win preserves the preference " + index);
            Check(menu.ReturnToMenu(), "return to selector after alternate mode win " + index);
        }

        Check(menu.Select(3) && menu.Launch(), "launch OP03");
        CheckHidden(guide, true, "OP03 opening");
        menu.Game.Restart();
        CheckHidden(guide, true, "OP03 retry");
        Check(menu.ReturnToMenu(), "return from OP03");
        Check(menu.Select(0) && menu.Launch(), "return to OP01");
        Hint(guide, 1, false, "OP01 after alternate modes");
        Check(menu.Game.SwitchMode(), "switch to training directly from gameplay");
        CheckHidden(guide, true, "training entered directly from OP01");
        Check(menu.Game.SwitchMode() && menu.Game.SwitchOperation(), "switch to OP02 directly from gameplay");
        CheckHidden(guide, true, "OP02 entered directly from OP01");
    }

    private static void TacticalTogglePreservesPreview()
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        CheckTacticalUnavailable(guide, true, "start");
        Launch(menu, 1);
        Mission game = menu.Game;
        Check(guide.TacticalAvailable && guide.TacticalEnabled, "active OP02 starts with tactical hints enabled");
        Check(game.Pick(Move.Bypass), "preview Bypass in OP02 before toggling tactical hints");
        int revision = game.Revision;
        Actor[] order = game.Order.ToArray();
        Actor[] preview = game.DisplayOrder.ToArray();

        guide.ToggleTactical();
        Check(guide.TacticalAvailable && !guide.TacticalEnabled && guide.Enabled && !guide.Available,
            "tactical toggle disables hints independently of the OP01 guide");
        Check(game.Revision == revision && game.Selected == Move.Bypass && game.Target == Actor.Raven
            && game.Charge == 1 && game.History.Count == 0 && game.Current == Actor.Lucid && game.Result == Outcome.Active
            && game.Order.SequenceEqual(order) && game.DisplayOrder.SequenceEqual(preview), "tactical toggle preserves pending preview and gameplay state");
        guide.ToggleTactical();
        Check(guide.TacticalEnabled && game.Selected == Move.Bypass && game.DisplayOrder.SequenceEqual(preview),
            "re-enabling tactical hints keeps the preview");
    }

    private static void TacticalPreferenceSurvivesRetryAndMenus()
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        Launch(menu, 1);
        guide.ToggleTactical();
        Confirm(menu.Game, guide, Move.Pass);
        Confirm(menu.Game, guide, Move.Attack);
        Check(menu.Game.Result == Outcome.Loss, "OP02 reaches a loss");
        CheckTacticalUnavailable(guide, false, "loss result");

        menu.Game.Restart();
        Check(guide.TacticalAvailable && !guide.TacticalEnabled, "OP02 retry preserves disabled tactical hints");
        Check(menu.ReturnToMenu(), "return from OP02 to selector");
        CheckTacticalUnavailable(guide, false, "selector");
        Check(menu.Select(2) && menu.Launch(), "launch training");
        CheckTacticalUnavailable(guide, false, "training");
        Check(menu.ReturnToMenu() && menu.Select(1) && menu.Launch(), "return to OP02 after training");
        Check(guide.TacticalAvailable && !guide.TacticalEnabled, "OP02 relaunch preserves disabled tactical hints");

        var newMenu = new OperationMenu();
        var newGuide = new FirstPlayGuide(newMenu);
        Launch(newMenu, 1);
        Check(newGuide.TacticalAvailable && newGuide.TacticalEnabled, "a fresh session defaults to enabled tactical hints");
    }

    private static void TacticalPreferenceSurvivesAdvancement()
    {
        var menu = new OperationMenu();
        var guide = new FirstPlayGuide(menu);
        Launch(menu, 1);
        guide.ToggleTactical();
        Check(menu.ReturnToMenu() && menu.Select(0) && menu.Launch(), "launch OP01 with tactical hints disabled");
        CheckTacticalUnavailable(guide, false, "OP01");
        guide.Toggle();
        Check(!guide.Enabled && !guide.TacticalEnabled, "OP01 toggle changes only the tutorial preference");
        guide.Toggle();
        Check(guide.Enabled, "re-enable the OP01 tutorial before its first win");

        foreach (Move move in new[] { Move.Delay, Move.Observe, Move.Suppress })
            Confirm(menu.Game, guide, move);
        Check(menu.Game.Result == Outcome.Win && !guide.Enabled && !guide.TacticalEnabled,
            "the first OP01 win disables only the tutorial");

        Check(menu.Advance() && menu.Game.SecondOperation && guide.TacticalAvailable && !guide.TacticalEnabled,
            "advancing to OP02 preserves disabled tactical hints independently of the tutorial");
        foreach (Move move in new[] { Move.Delay, Move.Attack, Move.Attack, Move.Bypass, Move.Observe, Move.Suppress })
            Confirm(menu.Game, guide, move);
        Check(menu.Game.Result == Outcome.Win, "OP02 reaches a win");
        CheckTacticalUnavailable(guide, false, "win result");
        Check(menu.Advance() && menu.Game.ThirdOperation && guide.TacticalAvailable && !guide.TacticalEnabled,
            "advancing to OP03 preserves disabled tactical hints");
        foreach (Move move in new[] { Move.Bypass, Move.Attack, Move.Observe, Move.Delay, Move.Attack, Move.Suppress })
            Confirm(menu.Game, guide, move);
        Check(menu.Advance() && menu.Game.FourthOperation && guide.TacticalAvailable && !guide.TacticalEnabled,
            "advancing to OP04 preserves disabled tactical hints");
        guide.ToggleTactical();
        Check(guide.TacticalEnabled && !guide.Enabled, "OP04 tactical toggle does not restore the OP01 tutorial");
        guide.ToggleTactical();
        foreach (Move move in new[] { Move.Pass, Move.Observe, Move.Bypass, Move.Attack, Move.Suppress })
            Confirm(menu.Game, guide, move);
        Check(menu.Advance() && menu.Game.FifthOperation && guide.TacticalAvailable && !guide.TacticalEnabled,
            "OP05 keeps the tactical preference from OP04");
        foreach (Move move in new[] { Move.Delay, Move.Observe, Move.Attack, Move.Bypass })
            Confirm(menu.Game, guide, move);
        guide.ToggleTactical();
        Check(guide.TacticalEnabled && menu.Game.CanSuppress && !guide.Available, "OP05 keeps the mark");
        Confirm(menu.Game, guide, Move.Suppress);
        CheckTacticalUnavailable(guide, true, "OP05 result");
    }

    private static void CheckTacticalUnavailable(FirstPlayGuide guide, bool enabled, string context)
    {
        guide.ToggleTactical();
        Check(!guide.TacticalAvailable && guide.TacticalEnabled == enabled,
            context + " disallows changing the tactical preference");
    }

    private static string Hint(FirstPlayGuide guide, int step, bool warning, string context)
    {
        string text = guide.Text;
        Check(guide.Available && guide.Enabled && guide.Step == step && guide.Warning == warning,
            context + " shows the expected guidance step and warning");
        Check(text.Length > 0 && text.Length <= 36 && !text.Contains('\r') && !text.Contains('\n'),
            context + " shows a short single-line hint");
        return text;
    }

    private static void CheckHidden(FirstPlayGuide guide, bool enabled, string context)
    {
        guide.Toggle();
        Check(!guide.Available && guide.Enabled == enabled && guide.Step == 0 && !guide.Warning && guide.Text == "",
            context + " hides guidance and rejects toggle without changing the preference");
    }

    private static void Launch(OperationMenu menu, int index) =>
        Check(menu.Start() && menu.Select(index) && menu.Launch(), "launch selector entry " + index);

    private static void Confirm(Mission game, FirstPlayGuide guide, Move move)
    {
        Check(game.Pick(move) && game.Confirm(), "confirm " + move);
        guide.AfterConfirm();
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
