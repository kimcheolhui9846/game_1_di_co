extends SceneTree

const TurnInput = preload("res://ui/turn_input.gd")
const Operation = preload("res://battle/operation.gd")
const NORMAL_ORDER = ["lucid", "aria", "warden", "raven"]
const REORDERED = ["lucid", "aria", "raven", "warden"]
const ROUTES = [
	["pass", "attack"],
	["pass", "observe"],
	["delay", "attack", "attack"],
	["delay", "observe", "attack"],
	["delay", "observe", "suppress"],
	["bypass", "attack", "attack"],
	["bypass", "observe", "attack"],
	["bypass", "observe", "suppress"],
]

class TestLogger extends Logger:
	var saw_error := false

	func _log_error(
		_function: String, _file: String, _line: int, _code: String, _rationale: String,
		_editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]
	) -> void:
		if error_type != Logger.ERROR_TYPE_WARNING:
			saw_error = true

var _failures: Array[String] = []
var _finished := false


func _initialize() -> void:
	var logger := TestLogger.new()
	OS.add_logger(logger)
	for actions: Array in ROUTES:
		_route(actions)
	_preview_and_cancel()
	_disabled_choice()
	_isolated_copies()
	_stale_selection()
	_restart_and_replay()
	_expect(not logger.saw_error, "no engine or script errors during tests")
	OS.remove_logger(logger)
	_finished = true
	if _failures.is_empty():
		print("PASS turn input: 8 routes, preview and cancel, disabled actions, data isolation, stale revision, restart and replay")
		quit(0)
	else:
		for failure in _failures:
			printerr("FAIL turn input: ", failure)
		quit(1)


func _process(_delta: float) -> bool:
	if not _finished:
		printerr("FAIL turn input: runner did not finish")
		quit(1)
	return false


func _route(actions: Array) -> void:
	var turns := TurnInput.new()
	var label := str(actions)
	var actors := ["lucid", "aria", "raven"]
	var choices := [["delay", "bypass", "pass"], ["observe", "attack"], ["suppress", "attack"]]
	var expected_log: Array = []
	var keeps_charge: bool = actions[0] == "pass"
	var final_order := NORMAL_ORDER if keeps_charge else REORDERED
	for index in range(actions.size()):
		var action: String = actions[index]
		var before: Dictionary = turns.view()
		_expect(before.get("actor") == actors[index], label + " active actor")
		_expect(before.get("choices") == choices[index], label + " displayed choices")
		_expect(before.get("selected") == "", label + " no automatic selection")
		_expect(before.get("revision") == index, label + " revision before commit")
		_expect(before.get("outcome") == "active", label + " active before commit")
		_expect(before.get("log") == expected_log, label + " log before commit")
		if not _expect(turns.pick(action), label + " picks " + action):
			return
		var picked: Dictionary = turns.view()
		var projection := {"ok": true, "reason": "", "revision": index, "order": final_order}
		if action == "delay":
			projection.merge({"target": "warden", "from": 3, "to": 4})
		elif action == "bypass":
			projection.merge({"target": "raven", "from": 4, "to": 3})
		var expected_pick := before.duplicate()
		expected_pick["selected"] = action
		expected_pick["projection"] = projection
		_expect(picked == expected_pick, label + " picking only sets selection and projection")
		if not _expect(turns.confirm(), label + " confirms " + action):
			return
		var confirmed: Dictionary = turns.view()
		_expect(confirmed.get("revision") == index + 1, label + " confirm advances one revision")
		_expect(confirmed.get("order") == final_order, label + " confirmed order")
		_expect(confirmed.get("charge") == (1 if keeps_charge else 0), label + " remaining charge")
		_expect_idle(confirmed, label + " successful confirm")
		_expect(not turns.confirm(), label + " rejects duplicate confirm")
		_expect(turns.view() == confirmed, label + " duplicate confirm leaves state intact")
		expected_log.append({"actor": actors[index], "action": action})

	var won: bool = actions.back() == "suppress"
	if not won:
		expected_log.append({"actor": "warden", "action": "close"})
	var terminal: Dictionary = turns.view()
	_expect(terminal.get("log") == expected_log, label + " terminal log")
	_expect(terminal.get("outcome") == ("win" if won else "loss"), label + " outcome")
	_expect(terminal.get("reason") == ("rescued" if won else "door_closed"), label + " outcome reason")
	_expect(terminal.get("actor") == "" and terminal.get("choices") == [], label + " no terminal choices")
	_expect(not turns.pick("attack"), label + " rejects a terminal attack")
	terminal["message"] = "terminal"
	_expect(turns.view() == terminal, label + " terminal pick reports reason and leaves operation intact")


func _preview_and_cancel() -> void:
	var turns := TurnInput.new()
	var initial: Dictionary = turns.view()
	_expect(initial.get("order") == NORMAL_ORDER and initial.get("charge") == 1, "initial order and charge")
	_expect_idle(initial, "initial view")
	_expect(not turns.confirm(), "unselected confirm is rejected")
	_expect(turns.view() == initial, "unselected confirm is a no-op")
	_expect(turns.pick("delay"), "delay can be previewed")
	var delay: Dictionary = turns.view()
	_expect(turns.pick("delay") and turns.view() == delay, "picking the same action repeats its preview")
	_expect(turns.pick("bypass"), "bypass replaces an armed delay")
	_expect(turns.view().get("selected") == "bypass", "bypass is now selected")
	turns.cancel()
	_expect(turns.view() == initial, "cancel clears preview without spending charge")
	_expect(not turns.confirm(), "cancelled action cannot be confirmed")
	_expect(turns.view() == initial, "confirm after cancel leaves operation intact")
	_expect(not turns.pick("observe"), "Lucid cannot pick Aria's observe")
	_expect(turns.view().get("message") == "wrong_actor", "wrong actor reason comes from Operation")
	turns.cancel()
	_expect(turns.view() == initial, "cancel also clears a rejection message")


func _disabled_choice() -> void:
	var turns := TurnInput.new()
	if not _commit_actions(turns, ["delay", "attack"]):
		return
	var raven: Dictionary = turns.view()
	_expect(raven.get("choices") == ["suppress", "attack"], "disabled suppress remains visible")
	_expect(raven.get("legal_actions") == ["attack"], "attack is Raven's only legal action")
	var disabled: Dictionary = raven.get("disabled_reasons", {})
	_expect(disabled.get("suppress") == "not_after_observe", "Raven receives the suppress restriction")
	_expect(disabled.get("bypass") == "no_charge", "spent charge reason remains available")
	_expect(turns.pick("attack"), "Raven can select attack")
	_expect(not turns.pick("suppress"), "Raven cannot select suppress after Aria attacks")
	raven["message"] = "not_after_observe"
	_expect(turns.view() == raven, "invalid suppress disarms attack and reports the reason")
	_expect(not turns.confirm(), "disarmed attack cannot be committed")
	_expect(turns.view() == raven, "confirm while disarmed preserves rejection and operation")
	_expect(not turns.pick("bypass"), "spent bypass cannot be picked")
	_expect(turns.view().get("message") == "no_charge", "spent charge is reported")
	_expect(not turns.pick("unknown"), "unknown action cannot be picked")
	_expect(turns.view().get("message") == "unknown_action", "unknown action is reported")
	_expect(turns.pick("attack"), "a valid pick can follow a rejected pick")
	_expect(turns.view().get("message") == "", "valid pick clears rejection")


func _isolated_copies() -> void:
	var turns := TurnInput.new()
	if not _expect(turns.pick("delay"), "select delay for copy isolation"):
		return
	var original: Dictionary = turns.view()
	var edited: Dictionary = turns.view()
	if not _expect(edited.get("projection", {}).has("order"), "delay projection exposes order"):
		return
	edited["order"].clear()
	edited["choices"].clear()
	edited["legal_actions"].clear()
	edited["disabled_reasons"].clear()
	edited["projection"]["order"].clear()
	edited["projection"]["target"] = "changed"
	edited["selected"] = "pass"
	_expect(turns.view() == original, "editing a view does not change the selected preview or operation")
	if not _expect(turns.confirm(), "confirm still uses the selected delay"):
		return
	var after: Dictionary = turns.view()
	var expected_log := [{"actor": "lucid", "action": "delay"}]
	if not _expect(after.get("log") == expected_log, "confirm uses the unedited action"):
		return
	var edited_log: Dictionary = turns.view()
	edited_log["log"][0]["actor"] = "changed"
	_expect(turns.view().get("log") == expected_log, "a view cannot mutate stored log entries")
	_expect(after.get("order") == REORDERED, "confirm uses the unedited order")


func _stale_selection() -> void:
	var operation := Operation.new()
	var turns := TurnInput.new(operation)
	if not _expect(turns.pick("delay"), "pick captures the operation revision"):
		return
	operation.restart()
	_expect(not turns.confirm(), "confirm rejects a selection captured before the revision changed")
	var rejected: Dictionary = turns.view()
	_expect(rejected.get("revision") == 1 and rejected.get("log") == [], "stale confirm preserves operation")
	_expect(rejected.get("message") == "stale_revision", "stale confirm reports the Operation reason")
	_expect(rejected.get("selected") == "" and rejected.get("projection") == {}, "stale confirm consumes selection")
	_expect(not turns.confirm() and turns.view() == rejected, "stale selection cannot be retried")


func _restart_and_replay() -> void:
	var turns := TurnInput.new()
	var initial: Dictionary = turns.view()
	if not _commit_actions(turns, ["bypass", "observe"]):
		return
	_expect(turns.pick("suppress"), "arm Raven's suppress before restart")
	turns.restart()
	initial["revision"] = 3
	_expect(turns.view() == initial, "mid-route restart restores the initial view at a new revision")
	_expect(not turns.confirm(), "restart disarms the pending action")
	_expect(turns.view() == initial, "confirm after restart leaves the reset state intact")
	var actions := ["bypass", "observe", "suppress"]
	if not _commit_actions(turns, actions):
		return
	var first_result: Dictionary = turns.view()
	_expect(first_result.get("outcome") == "win", "restarted route can win")
	turns.restart()
	initial["revision"] = 7
	_expect(turns.view() == initial, "terminal restart restores initial view")
	if not _commit_actions(turns, actions):
		return
	first_result["revision"] = 10
	_expect(turns.view() == first_result, "replay produces the same terminal view at a new revision")


func _commit_actions(turns: TurnInput, actions: Array) -> bool:
	for action: String in actions:
		if not _expect(turns.pick(action) and turns.confirm(), "scenario commits " + action):
			return false
	return true


func _expect_idle(state: Dictionary, label: String) -> void:
	_expect(state.get("selected") == "", label + " clears selection")
	_expect(state.get("projection") == {}, label + " clears projection")
	_expect(state.get("message") == "", label + " clears message")


func _expect(condition: bool, description: String) -> bool:
	if not condition:
		_failures.append(description)
	return condition
