extends RefCounted

const Operation = preload("res://battle/operation.gd")
const CHOICES_BY_ACTOR = {
	"lucid": ["delay", "bypass", "pass"],
	"aria": ["observe", "attack"],
	"raven": ["suppress", "attack"],
}

var _operation: Operation
var _selected := ""
var _selected_revision := -1
var _projection := {}
var _message := ""


func _init(operation: Operation = null) -> void:
	_operation = operation if operation != null else Operation.new()


func view() -> Dictionary:
	var state := _operation.snapshot()
	state["choices"] = CHOICES_BY_ACTOR.get(state["actor"], []).duplicate()
	state["selected"] = _selected
	state["projection"] = _projection.duplicate(true)
	state["message"] = _message
	return state


func pick(action: String) -> bool:
	cancel()
	var revision: int = _operation.snapshot()["revision"]
	var projection := _operation.preview(action, revision)
	if not projection["ok"]:
		_message = projection["reason"]
		return false
	_selected = action
	_selected_revision = revision
	_projection = projection
	return true


func confirm() -> bool:
	if _selected.is_empty():
		return false
	var action := _selected
	var revision := _selected_revision
	cancel()
	if _operation.commit(action, revision):
		return true
	_message = _operation.preview(action, revision)["reason"]
	return false


func cancel() -> void:
	_selected = ""
	_selected_revision = -1
	_projection.clear()
	_message = ""


func restart() -> void:
	cancel()
	_operation.restart()
