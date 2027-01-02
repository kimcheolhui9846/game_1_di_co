extends RefCounted

const INITIAL_ORDER = ["lucid", "aria", "warden", "raven"]
const ACTION_ACTORS = {
	"delay": ["lucid"], "bypass": ["lucid"], "pass": ["lucid"],
	"observe": ["aria"], "attack": ["aria", "raven"], "suppress": ["raven"],
}
const REORDER_TARGETS = {"delay": "warden", "bypass": "raven"}

var _order: Array = INITIAL_ORDER.duplicate()
var _turn_index := 0
var _charge := 1
var _revision := 0
var _outcome := "active"
var _reason := ""
var _log: Array[Dictionary] = []


func snapshot() -> Dictionary:
	var legal_actions: Array[String] = []
	var disabled_reasons := {}
	for action: String in ACTION_ACTORS:
		var disabled_reason := _rejection_reason(action, _revision)
		if disabled_reason.is_empty():
			legal_actions.append(action)
		else:
			disabled_reasons[action] = disabled_reason
	return {
		"order": _order.duplicate(), "actor": _actor(), "charge": _charge, "revision": _revision,
		"outcome": _outcome, "reason": _reason, "log": _log.duplicate(true),
		"legal_actions": legal_actions, "disabled_reasons": disabled_reasons,
	}


func preview(action: String, expected_revision: int) -> Dictionary:
	var reason := _rejection_reason(action, expected_revision)
	if not reason.is_empty():
		return {"ok": false, "reason": reason, "revision": _revision}

	var order := _order.duplicate()
	var projection := {"ok": true, "reason": "", "revision": _revision, "order": order}
	if REORDER_TARGETS.has(action):
		var target: String = REORDER_TARGETS[action]
		var from := order.find(target)
		var to := from + (1 if action == "delay" else -1)
		order.remove_at(from)
		order.insert(to, target)
		projection.merge({"target": target, "from": from + 1, "to": to + 1})
	return projection


func commit(action: String, expected_revision: int) -> bool:
	var projection := preview(action, expected_revision)
	if not projection["ok"]:
		return false

	_log.append({"actor": _actor(), "action": action})
	_order = projection["order"]
	if REORDER_TARGETS.has(action):
		_charge -= 1
	_revision += 1
	if action == "suppress":
		_outcome = "win"
		_reason = "rescued"
	else:
		_turn_index += 1
		if _actor() == "warden":
			_log.append({"actor": "warden", "action": "close"})
			_outcome = "loss"
			_reason = "door_closed"
	return true


func restart() -> void:
	_order = INITIAL_ORDER.duplicate()
	_turn_index = 0
	_charge = 1
	_revision += 1
	_outcome = "active"
	_reason = ""
	_log.clear()


func _actor() -> String:
	return _order[_turn_index] if _outcome == "active" else ""


func _rejection_reason(action: String, expected_revision: int) -> String:
	if expected_revision != _revision:
		return "stale_revision"
	if _outcome != "active":
		return "terminal"
	if not ACTION_ACTORS.has(action):
		return "unknown_action"
	if REORDER_TARGETS.has(action) and _charge == 0:
		return "no_charge"
	if _actor() not in ACTION_ACTORS[action]:
		return "wrong_actor"
	if action == "suppress" and _log.back() != {"actor": "aria", "action": "observe"}:
		return "not_after_observe"
	return ""
