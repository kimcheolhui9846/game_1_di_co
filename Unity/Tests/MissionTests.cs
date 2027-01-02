using System;
using System.Collections.Generic;
using System.Linq;
using Reorder;

public static class MissionTests
{
    private static readonly Actor[] NormalOrder = { Actor.Lucid, Actor.Aria, Actor.Warden, Actor.Raven };
    private static readonly Actor[] Reordered = { Actor.Lucid, Actor.Aria, Actor.Raven, Actor.Warden };

    public static int Main()
    {
        try
        {
            Route(NormalOrder, Outcome.Loss, Move.Pass, Move.Attack);
            Route(NormalOrder, Outcome.Loss, Move.Pass, Move.Observe);
            Route(Reordered, Outcome.Loss, Move.Delay, Move.Attack, Move.Attack);
            Route(Reordered, Outcome.Loss, Move.Delay, Move.Observe, Move.Attack);
            Route(Reordered, Outcome.Win, Move.Delay, Move.Observe, Move.Suppress);
            Route(Reordered, Outcome.Loss, Move.Bypass, Move.Attack, Move.Attack);
            Route(Reordered, Outcome.Loss, Move.Bypass, Move.Observe, Move.Attack);
            Route(Reordered, Outcome.Win, Move.Bypass, Move.Observe, Move.Suppress);
            PreviewAndCancel();
            RejectInvalidMoves();
            RejectStaleCommits();
            RestartAndReplay();
            KeepCollectionsReadOnly();
            Console.WriteLine("PASS mission: 8 routes, preview and cancel, invalid and stale input, restart and replay, read-only state");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL mission: " + error);
            return 1;
        }
    }

    private static void Route(Actor[] finalOrder, Outcome result, params Move[] moves)
    {
        var mission = new Mission();
        var expectedActors = new[] { Actor.Lucid, Actor.Aria, Actor.Raven };
        var expectedChoices = new[]
        {
            new[] { Move.Delay, Move.Bypass, Move.Pass },
            new[] { Move.Observe, Move.Attack },
            new[] { Move.Suppress, Move.Attack }
        };
        var route = string.Join(" / ", moves);

        for (int index = 0; index < moves.Length; index++)
        {
            Move move = moves[index];
            string turn = route + " at " + expectedActors[index];
            Check(mission.Current == expectedActors[index], turn + " current actor");
            Check(mission.Choices.SequenceEqual(expectedChoices[index]), turn + " choices");
            Check(mission.Result == Outcome.Active && mission.Revision == index, turn + " active revision");
            Check(mission.History.SequenceEqual(moves.Take(index)), turn + " history before commit");
            Check(mission.CanSuppress == (index == 2 && moves[1] == Move.Observe), turn + " suppress condition");

            Check(mission.Pick(move), turn + " pick " + move);
            Check(mission.Selected == move, turn + " selection");
            Check(mission.DisplayOrder.SequenceEqual(finalOrder), turn + " projected order");
            Check(mission.Order.SequenceEqual(index == 0 ? NormalOrder : finalOrder), turn + " committed order during preview");
            Check(mission.Confirm(), turn + " confirm " + move);
            Check(mission.Order.SequenceEqual(finalOrder), turn + " committed order after confirm");
            Check(mission.Charge == (moves[0] == Move.Pass ? 1 : 0), turn + " remaining charge");
            Check(mission.Selected == Move.None && mission.Target == Actor.None, turn + " confirm clears preview");
            Check(!mission.Confirm() && mission.Revision == index + 1, turn + " duplicate confirm is inert");
        }

        IEnumerable<Move> history = result == Outcome.Loss ? moves.Concat(new[] { Move.Close }) : moves;
        Check(mission.Result == result && mission.Current == Actor.None, route + " terminal outcome");
        Check(mission.Choices.Count == 0 && !mission.CanSuppress, route + " terminal restrictions");
        Check(!mission.Pick(Move.Attack) && !mission.Commit(Move.Attack, mission.Revision), route + " rejects terminal input");
        Check(mission.History.SequenceEqual(history) && mission.Revision == moves.Length, route + " terminal history and revision");
    }

    private static void PreviewAndCancel()
    {
        var mission = new Mission();
        Check(mission.Order.SequenceEqual(NormalOrder) && mission.DisplayOrder.SequenceEqual(NormalOrder), "initial order");
        Check(mission.Charge == 1 && !mission.Confirm(), "initial charge and unarmed confirm");
        Check(mission.Pick(Move.Delay) && mission.Target == Actor.Warden, "Delay moves Warden later");
        Check(mission.DisplayOrder.SequenceEqual(Reordered), "Delay projects Warden in slot four");
        Check(mission.Pick(Move.Delay) && mission.Target == Actor.Warden, "repeated Delay preserves its preview");
        Check(mission.Pick(Move.Bypass) && mission.Target == Actor.Raven, "Bypass moves Raven earlier and replaces Delay");
        Check(mission.DisplayOrder.SequenceEqual(Reordered), "Bypass projects Raven in slot three");
        mission.Cancel();
        Check(mission.Selected == Move.None && mission.Target == Actor.None, "cancel clears preview");
        Check(mission.DisplayOrder.SequenceEqual(NormalOrder), "cancel restores displayed order");
        Check(!mission.Confirm() && mission.Revision == 0 && mission.Charge == 1 && mission.History.Count == 0,
            "preview and cancel do not spend charge, record moves, or advance the turn");
    }

    private static void RejectInvalidMoves()
    {
        var mission = new Mission();
        Check(mission.Pick(Move.Delay), "arm Delay before attempting wrong-actor move");
        Check(!mission.Pick(Move.Observe) && !mission.Confirm(), "wrong-actor pick disarms Delay");
        Check(!mission.Pick(Move.None) && !mission.Pick((Move)99), "reject absent or unknown choice");
        Check(!mission.Commit(Move.Close, 0), "Close may only be automatic");
        Check(mission.Revision == 0 && mission.History.Count == 0, "invalid initial moves have no effects");
        Play(mission, Move.Delay, Move.Attack);
        Check(mission.Current == Actor.Raven && mission.Choices[0] == Move.Suppress, "locked Suppress stays visible");
        Check(mission.Pick(Move.Attack), "Raven stages Attack");
        Check(!mission.Pick(Move.Suppress) && !mission.CanSuppress, "Raven cannot Suppress after Aria attacks");
        Check(!mission.Confirm() && mission.Selected == Move.None && mission.History.Count == 2, "locked Suppress disarms Attack");
        Check(!mission.Commit(Move.Bypass, mission.Revision) && mission.Charge == 0, "spent charge cannot be reused");
        Play(mission, Move.Attack);
        Check(mission.Result == Outcome.Loss, "Raven can still attack after invalid input");
    }

    private static void RejectStaleCommits()
    {
        var mission = new Mission();
        Play(mission, Move.Delay);
        int ariaRevision = mission.Revision;
        Play(mission, Move.Attack);
        Check(mission.Pick(Move.Attack), "Raven stages its own Attack");
        Check(!mission.Commit(Move.Attack, ariaRevision), "Aria's delayed duplicate cannot attack for Raven");
        Check(mission.Current == Actor.Raven && mission.Selected == Move.Attack, "stale commit leaves the valid selection intact");
        Check(mission.Confirm() && mission.Result == Outcome.Loss, "Raven's revision can confirm Attack");

        mission.Restart();
        int lucidRevision = mission.Revision;
        Check(mission.Pick(Move.Bypass), "arm Bypass before a separate commit");
        Check(mission.Commit(Move.Pass, lucidRevision), "a current-revision direct commit is valid");
        Check(!mission.Confirm() && mission.Selected == Move.None && mission.Current == Actor.Aria,
            "direct commit invalidates the previously staged move");
        Check(mission.Order.SequenceEqual(NormalOrder) && mission.Charge == 1, "direct Pass did not commit Bypass");
    }

    private static void RestartAndReplay()
    {
        var mission = new Mission();
        Play(mission, Move.Pass, Move.Observe);
        int lostRevision = mission.Revision;
        mission.Restart();
        Check(mission.Revision == lostRevision + 1, "loss restart advances revision");
        Check(!mission.Commit(Move.Pass, lostRevision), "loss restart invalidates the old revision");
        Play(mission, Move.Bypass, Move.Observe);
        Check(mission.Pick(Move.Suppress), "arm Suppress before active restart");
        int selectedRevision = mission.Revision;
        mission.Restart();
        Check(mission.Revision == selectedRevision + 1 && mission.Result == Outcome.Active, "active restart advances revision");
        Check(mission.Current == Actor.Lucid && mission.Charge == 1 && mission.History.Count == 0, "restart restores Lucid turn");
        Check(mission.DisplayOrder.SequenceEqual(NormalOrder) && mission.Target == Actor.None, "restart restores order and clears target");
        Check(!mission.Confirm() && !mission.Commit(Move.Pass, selectedRevision), "restart invalidates selection and old commit tokens");

        Play(mission, Move.Bypass, Move.Observe, Move.Suppress);
        Check(mission.Result == Outcome.Win, "route wins after restart");
        int wonRevision = mission.Revision;
        mission.Restart();
        Check(mission.Revision == wonRevision + 1, "win restart advances revision");
        Play(mission, Move.Bypass, Move.Observe, Move.Suppress);
        Check(mission.Result == Outcome.Win && mission.History.SequenceEqual(new[] { Move.Bypass, Move.Observe, Move.Suppress }),
            "replaying the route produces the same win and history");
    }

    private static void KeepCollectionsReadOnly()
    {
        var mission = new Mission();
        IReadOnlyList<Actor> initialOrder = mission.Order;
        IReadOnlyList<Move> initialHistory = mission.History;
        CheckReadOnly(mission.Choices, Move.Close, "choices");
        CheckReadOnly(mission.Order, Actor.None, "committed order");
        Check(mission.Pick(Move.Bypass), "arm Bypass for preview isolation");
        CheckReadOnly(mission.DisplayOrder, Actor.None, "projected order");
        Check(mission.Confirm(), "confirm after inspecting collections");
        CheckReadOnly(mission.History, Move.Close, "history");
        Check(mission.Order.SequenceEqual(Reordered) && mission.History.SequenceEqual(new[] { Move.Bypass }),
            "published views cannot corrupt committed state");
        Check(initialOrder.SequenceEqual(NormalOrder) && initialHistory.Count == 0, "prior views remain snapshots");
        var another = new Mission();
        Check(another.Order.SequenceEqual(NormalOrder) && another.History.Count == 0, "missions have independent state");
    }

    private static void CheckReadOnly<T>(IReadOnlyList<T> items, T invalidValue, string label)
    {
        if (!(items is IList<T> list))
            return;

        try
        {
            list[0] = invalidValue;
            throw new InvalidOperationException(label + " exposes a writable index");
        }
        catch (NotSupportedException)
        {
        }
    }

    private static void Play(Mission mission, params Move[] moves)
    {
        foreach (Move move in moves)
            Check(mission.Pick(move) && mission.Confirm(), "scenario plays " + move);
    }

    private static void Check(bool condition, string explanation)
    {
        if (!condition)
            throw new InvalidOperationException(explanation);
    }
}
