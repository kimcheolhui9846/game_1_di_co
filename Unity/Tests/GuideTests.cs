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
        Console.WriteLine("PASS first-play guide: 8 OP01 routes, previews and warnings, toggle and retry, menu and alternate-mode guards");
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
