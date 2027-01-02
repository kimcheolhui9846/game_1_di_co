extends SceneTree

const Operation = preload("res://battle/operation.gd")
const NORMAL_ORDER = ["lucid", "aria", "warden", "raven"]
const REORDERED = ["lucid", "aria", "raven", "warden"]
const PUBLIC_ACTIONS = ["delay", "bypass", "pass", "observe", "attack", "suppress"]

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
	_run(logger)
	OS.remove_logger(logger)


func _run(logger: TestLogger) -> void:
	var completed := _initial_state()
	if completed:
		_expect(_route("P1", ["pass", "attack"], NORMAL_ORDER, "loss"), "P1 completed")
		_expect(_route("P2", ["pass", "observe"], NORMAL_ORDER, "loss"), "P2 completed")
		_expect(_route("D1", ["delay", "attack", "attack"], REORDERED, "loss"), "D1 completed")
		_expect(_route("D2", ["delay", "observe", "attack"], REORDERED, "loss"), "D2 completed")
		_expect(_route("D3", ["delay", "observe", "suppress"], REORDERED, "win"), "D3 completed")
		_expect(_route("B1", ["bypass", "attack", "attack"], REORDERED, "loss"), "B1 completed")
		_expect(_route("B2", ["bypass", "observe", "attack"], REORDERED, "loss"), "B2 completed")
		_expect(_route("B3", ["bypass", "observe", "suppress"], REORDERED, "win"), "B3 completed")
		_expect(_rejections(), "rejection checks completed")
		_expect(_isolated_copies(), "isolation checks completed")
		_expect(_restart_and_replay(), "restart and replay checks completed")
	_expect(not logger.saw_error, "no engine or script errors during tests")
	_finished = true
	if completed and _failures.is_empty():
		print("PASS operation: 8 routes, rejection order, data isolation, restart and replay")
		quit(0)
	else:
		for failure in _failures:
			printerr("FAIL operation: ", failure)
		quit(1)


func _process(_delta: float) -> bool:
	# A script error in initialization must still produce a failing exit code.
	if not _finished:
		printerr("FAIL operation: runner did not finish")
		quit(1)
	return false


func _initial_state() -> bool:
	var operation := Operation.new()
	var expected := {
		"order": NORMAL_ORDER, "actor": "lucid", "charge": 1, "revision": 0,
		"outcome": "active", "reason": "", "log": [],
		"legal_actions": ["delay", "bypass", "pass"],
		"disabled_reasons": {
			"observe": "wrong_actor", "attack": "wrong_actor", "suppress": "wrong_actor",
		},
	}
	return _expect(operation.snapshot() == expected, "initial snapshot exposes the Lucid turn")


func _route(label: String, actions: Array, order: Array, outcome: String) -> bool:
	var operation := Operation.new()
	var expected_log: Array = []
	var actors := ["lucid", "aria", "raven"]
	for index in range(actions.size()):
		var action: String = actions[index]
		var before := operation.snapshot()
		_expect(before.get("actor") == actors[index], "%s actor before %s" % [label, action])
		_expect(before.get("revision") == index, "%s revision before %s" % [label, action])
		if index == 1:
			_expect(before.get("legal_actions") == ["observe", "attack"], label + " Aria choices")
		if index == 2:
			var legal := ["attack", "suppress"] if actions[1] == "observe" else ["attack"]
			_expect(before.get("legal_actions") == legal, label + " Raven choices")
		var projection := operation.preview(action, index)
		var expected_projection := {"ok": true, "reason": "", "revision": index, "order": order}
		if action == "delay":
			expected_projection.merge({"target": "warden", "from": 3, "to": 4})
		if action == "bypass":
			expected_projection.merge({"target": "raven", "from": 4, "to": 3})
		_expect(projection == expected_projection, "%s %s projection" % [label, action])
		_expect(operation.snapshot() == before, label + " preview leaves state intact")
		if not _expect(operation.commit(action, index), "%s accepts %s" % [label, action]):
			return false
		var after := operation.snapshot()
		_expect(after.get("order") == projection.get("order"), label + " commit matches preview")
		_expect(after.get("revision") == index + 1, label + " commit advances one revision")
		expected_log.append({"actor": actors[index], "action": action})
		if index < actions.size() - 1:
			_expect(after.get("outcome") == "active" and after.get("reason") == "", label + " stays active")
			_expect(after.get("log") == expected_log, label + " logs only committed actions so far")
	if outcome == "loss":
		expected_log.append({"actor": "warden", "action": "close"})
	var terminal := operation.snapshot()
	var expected_disabled := {}
	for action in PUBLIC_ACTIONS:
		expected_disabled[action] = "terminal"
	_expect(terminal.get("disabled_reasons") == expected_disabled, label + " terminal disabled reasons")
	_expect(terminal.get("log") == expected_log, label + " complete action log")
	_expect(terminal.get("outcome") == outcome, label + " outcome")
	var reason := "rescued" if outcome == "win" else "door_closed"
	_expect(terminal.get("reason") == reason, label + " outcome reason")
	_expect(terminal.get("actor") == "" and terminal.get("legal_actions") == [], label + " no terminal turn")
	var charge := 1 if actions[0] == "pass" else 0
	_expect(terminal.get("charge") == charge, label + " remaining charge")
	return true


func _rejections() -> bool:
	var operation := Operation.new()
	_expect(_reject(operation, "damage", -1, "stale_revision"), "stale wins over unknown")
	_expect(_reject(operation, "damage", 0, "unknown_action"), "damage is unknown")
	_expect(_reject(operation, "close", 0, "unknown_action"), "Warden close is automatic")
	_expect(_reject(operation, "observe", 0, "wrong_actor"), "Lucid cannot observe")
	if not _expect(operation.commit("delay", 0), "start rejection scenario"):
		return false
	_expect(_reject(operation, "delay", 0, "stale_revision"), "duplicate delay is stale")
	_expect(_reject(operation, "bypass", 1, "no_charge"), "spent charge wins over actor mismatch")
	_expect(_reject(operation, "suppress", 1, "wrong_actor"), "Aria cannot suppress")
	var aria := operation.snapshot()
	_expect(aria.get("disabled_reasons") == {
		"delay": "no_charge", "bypass": "no_charge", "pass": "wrong_actor", "suppress": "wrong_actor",
	}, "Aria disabled reasons after a reorder")
	if not _expect(operation.commit("attack", 1), "Aria attacks instead of observing"):
		return false
	_expect(_reject(operation, "attack", 1, "stale_revision"), "Aria's duplicate cannot act for Raven")
	_expect(_reject(operation, "suppress", 2, "not_after_observe"), "Raven needs Aria's observe")
	var raven := operation.snapshot()
	_expect(raven.get("disabled_reasons") == {
		"delay": "no_charge", "bypass": "no_charge", "pass": "wrong_actor",
		"observe": "wrong_actor", "suppress": "not_after_observe",
	}, "Raven disabled reasons after an attack")
	if not _expect(operation.commit("attack", 2), "finish rejection scenario"):
		return false
	_expect(_reject(operation, "attack", 2, "stale_revision"), "stale wins over terminal")
	_expect(_reject(operation, "damage", 3, "terminal"), "terminal wins over unknown")
	_expect(_reject(operation, "delay", 3, "terminal"), "terminal wins over spent charge")
	_expect(_reject(operation, "attack", 3, "terminal"), "terminal disallows another attack")
	operation.restart()
	var restarted := operation.snapshot()
	_expect(restarted.get("actor") == "lucid" and restarted.get("outcome") == "active", "loss can restart")
	_expect(restarted.get("log") == [] and restarted.get("charge") == 1, "loss restart clears log and restores charge")
	_expect(_reject(operation, "pass", 3, "stale_revision"), "loss restart invalidates the terminal token")
	return true


func _isolated_copies() -> bool:
	var operation := Operation.new()
	var before := operation.snapshot()
	var projection := operation.preview("delay", 0)
	if not _expect(projection.has("order"), "delay preview contains an editable copy of order"):
		return false
	projection["order"][0] = "changed"
	projection["target"] = "changed"
	projection["from"] = 99
	projection["to"] = 99
	projection["revision"] = 99
	_expect(operation.snapshot() == before, "discarding a changed preview preserves state")
	_expect(operation.preview("bypass", 0).get("target") == "raven", "previews are independent")
	if not _expect(operation.commit("delay", 0), "commit recomputes a discarded preview"):
		return false
	var saved := operation.snapshot()
	var edited := operation.snapshot()
	var expected_log := [{"actor": "lucid", "action": "delay"}]
	if not _expect(edited.get("log") == expected_log, "isolation scenario starts with a delay log"):
		return false
	edited["order"].clear()
	edited["legal_actions"].clear()
	edited["disabled_reasons"]["delay"] = "changed"
	edited["log"][0]["actor"] = "changed"
	edited["log"].append({"actor": "changed", "action": "changed"})
	_expect(operation.snapshot() == saved, "editing a nested snapshot leaves state intact")
	_expect(saved.get("log") == expected_log, "snapshots do not share entries or log arrays")
	_expect(saved.get("order") == REORDERED, "commit uses the recomputed order")
	return true


func _restart_and_replay() -> bool:
	var operation := Operation.new()
	var initial := operation.snapshot()
	var interrupted := Operation.new()
	if not _expect(interrupted.commit("delay", 0) and interrupted.commit("observe", 1), "reach Raven with the charge spent"):
		return false
	_expect(interrupted.preview("suppress", 2).get("ok") == true, "Raven can suppress before restart")
	interrupted.restart()
	var interrupted_reset := initial.duplicate()
	interrupted_reset["revision"] = 3
	_expect(interrupted.snapshot() == interrupted_reset, "mid-route restart restores the full initial state")
	_expect(_reject(interrupted, "suppress", 2, "stale_revision"), "mid-route restart invalidates Raven's suppress token")

	operation.restart()
	_expect(operation.snapshot().get("revision") == 1, "restart advances an unused revision")
	_expect(_reject(operation, "delay", 0, "stale_revision"), "restart invalidates the initial token")
	var actions := ["bypass", "observe", "suppress"]
	for index in range(actions.size()):
		if not _expect(operation.commit(actions[index], index + 1), "commit before replay"):
			return false
	var first_result := operation.snapshot()
	operation.restart()
	_expect(_reject(operation, "bypass", 4, "stale_revision"), "restart invalidates the terminal token")
	initial["revision"] = 5
	_expect(operation.snapshot() == initial, "restart restores the initial gameplay state")
	for index in range(actions.size()):
		if not _expect(operation.commit(actions[index], index + 5), "replay commits the same action"):
			return false
	first_result["revision"] = 8
	_expect(operation.snapshot() == first_result, "replay repeats the same result at a new revision")
	_expect(_reject(operation, "suppress", 8, "terminal"), "win disallows a repeated suppress")
	return true


func _reject(operation: Operation, action: String, revision: int, reason: String) -> bool:
	var before: Dictionary = operation.snapshot()
	var expected := {"ok": false, "reason": reason, "revision": before.get("revision")}
	var preview_matches := _expect(operation.preview(action, revision) == expected, action + " preview returns " + reason)
	var commit_rejected := _expect(not operation.commit(action, revision), action + " commit rejects " + reason)
	var unchanged := _expect(operation.snapshot() == before, action + " rejection preserves state")
	return preview_matches and commit_rejected and unchanged


func _expect(condition: bool, description: String) -> bool:
	if not condition:
		_failures.append(description)
	return condition
