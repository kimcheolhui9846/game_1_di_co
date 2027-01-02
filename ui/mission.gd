extends "res://ui/ink.gd"

const TurnInput = preload("res://ui/turn_input.gd")
const Platform = preload("res://ui/platform.gd")
const ACTIONS = {
	"delay": ["지연 명령", "워든 한 칸 뒤로", "조작권 1"],
	"bypass": ["우회 실행", "레이븐 한 칸 앞으로", "조작권 1"],
	"pass": ["차례 넘김", "순서 유지", "소모 없음"],
	"observe": ["약점 관측", "워든의 방패에 표식 부여", "연계 준비"],
	"attack": ["일반 공격", "폐쇄 명령은 유지됩니다", "공격"],
	"suppress": ["제압", "워든의 폐쇄 명령 취소", "연계"],
	"close": ["격리문 폐쇄"],
}
const ROLES = {"lucid": "해커", "aria": "예언자", "raven": "전직 집행관"}

var turns := TurnInput.new()
var platform := Platform.new()
var buttons := {}
var state: Dictionary


func _ready() -> void:
	add_child(platform)
	platform.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	platform.mouse_filter = MOUSE_FILTER_IGNORE
	for id in ["pick0", "pick1", "pick2", "cancel", "confirm", "retry"]:
		var button := Button.new()
		button.name = id
		button.focus_mode = FOCUS_NONE
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		# The HUD draws the face. The native controls own pointer capture and release.
		button.self_modulate.a = 0.0
		button.mouse_entered.connect(queue_redraw)
		button.mouse_exited.connect(queue_redraw)
		button.pressed.connect(_command.bind(id))
		buttons[id] = button
		add_child(button)
	_refresh()


func _input(event: InputEvent) -> void:
	# A second click at the commit position can land on the newly revealed retry.
	if event is InputEventMouseButton and event.double_click and state.outcome != "active":
		get_viewport().set_input_as_handled()
		return
	if event is not InputEventKey or not event.pressed or event.echo:
		return
	if event.alt_pressed or event.ctrl_pressed or event.meta_pressed or event.shift_pressed:
		return
	var mapping := {KEY_1: "pick0", KEY_2: "pick1", KEY_3: "pick2",
			KEY_ENTER: "confirm", KEY_KP_ENTER: "confirm", KEY_ESCAPE: "cancel", KEY_R: "retry"}
	if mapping.has(event.keycode):
		get_viewport().set_input_as_handled()
		_command(mapping[event.keycode])


func _command(id: String) -> void:
	if not buttons[id].visible or buttons[id].disabled:
		return
	match id:
		"confirm":
			turns.confirm()
		"cancel":
			turns.cancel()
		"retry":
			turns.restart()
		_:
			turns.pick(state.choices[int(id.right(1))])
	_refresh()


func _place(id: String, box: Rect2, title: String, enabled := true) -> void:
	var button: Button = buttons[id]
	button.position = box.position
	button.size = box.size
	button.accessibility_name = title
	button.disabled = not enabled
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND if enabled else CURSOR_ARROW
	button.show()


func _refresh() -> void:
	state = turns.view()
	for button in buttons.values():
		button.hide()
	if state.outcome == "active":
		var width: float = 978.0 / state.choices.size()
		for i in state.choices.size():
			var action: String = state.choices[i]
			var id := "pick%d" % i
			_place(id, Rect2(356 + width * i, 882, width - 14, 156), ACTIONS[action][0])
			if state.disabled_reasons.has(action):
				# Keep receiving attempts so an invalid choice cancels the prior preview.
				buttons[id].mouse_default_cursor_shape = CURSOR_ARROW
				buttons[id].accessibility_name += " 잠김"
		var staged: bool = not state.selected.is_empty()
		_place("cancel", Rect2(1358, 882, 188, 156), "취소", staged)
		_place("confirm", Rect2(1562, 882, 295, 156), "명령 확정", staged)
	else:
		_place("retry", Rect2(1400, 897, 420, 108), "재도전")
	platform.present(state)
	queue_redraw()


func _draw() -> void:
	draw_rect(Rect2(0, 0, 1920, 1080), NIGHT)
	_header()
	_timeline()
	draw_rect(Rect2(0, 810, 1920, 3), RULE)
	if state.outcome == "active":
		_actions()
	else:
		_result()


func _header() -> void:
	for x in [72, 87, 102]:
		draw_colored_polygon(PackedVector2Array([Vector2(x, 30), Vector2(x + 10, 30),
				Vector2(x - 4, 65), Vector2(x - 14, 65)]), MINT)
	label("RE:ORDER", Rect2(126, 15, 218, 66), 42, PAPER, HORIZONTAL_ALIGNMENT_LEFT, display)
	draw_rect(Rect2(357, 28, 2, 41), RULE)
	label("OP. 01", Rect2(386, 20, 121, 56), 26, MINT, HORIZONTAL_ALIGNMENT_LEFT, mono)
	label("격리문이 닫히기 전에 생존자를 구조하세요", Rect2(513, 16, 880, 64), 29, PAPER, HORIZONTAL_ALIGNMENT_LEFT, heavy)
	label("조작권", Rect2(1586, 20, 96, 56), 24, MUTED)
	var tint := MINT if state.charge > 0 else MUTED
	slab(Rect2(1686, 31, 30, 34), tint, 8)
	label("%d / 1" % state.charge, Rect2(1736, 18, 118, 60), 32, tint, HORIZONTAL_ALIGNMENT_RIGHT, mono)


func _timeline() -> void:
	var projection: Dictionary = state.projection
	var order: Array = projection.get("order", state.order)
	for i in order.size():
		var actor: String = order[i]
		var active: bool = state.actor == actor
		var moved: bool = projection.get("target", "") == actor
		var hazard: bool = actor == "warden" and state.outcome != "win"
		var x := 62.0 + 459.0 * i
		var accent: Color = ACCENTS[actor]
		var border := accent if active or moved or hazard else RULE
		var fill := Color("#193a38") if active else (Color("#32241f") if hazard else PANEL)
		slab(Rect2(x, 97, 416, 87), fill, 13, border)
		draw_rect(Rect2(x, 98, 6, 64), accent)
		label("0%d" % (i + 1), Rect2(x + 26, 97, 65, 87), 32, accent, HORIZONTAL_ALIGNMENT_LEFT, mono)
		draw_rect(Rect2(x + 91, 118, 2, 45), Color(RULE, 0.95))
		var name_x := 103 if moved and hazard else 116
		label(NAMES[actor], Rect2(x + name_x, 97, 134, 87), 32, PAPER, HORIZONTAL_ALIGNMENT_LEFT, heavy)
		if moved:
			_move_hint(Vector2(x + 337, 141), projection, accent)
			if hazard:
				warning(Vector2(x + 195, 140), DANGER)
				label("폐쇄", Rect2(x + 219, 97, 48, 87), 22, DANGER)
		elif active:
			label("현재 차례", Rect2(x + 249, 97, 140, 87), 23, accent, HORIZONTAL_ALIGNMENT_RIGHT, heavy)
		elif hazard:
			warning(Vector2(x + 284, 140), DANGER)
			label("폐쇄" if state.outcome == "loss" else "폐쇄 예정", Rect2(x + 303, 97, 102, 87), 21, DANGER, HORIZONTAL_ALIGNMENT_CENTER, heavy)
		elif actor == "warden" and state.outcome == "win":
			label("폐쇄 취소", Rect2(x + 252, 97, 140, 87), 22, MINT, HORIZONTAL_ALIGNMENT_RIGHT)
		if i < 3:
			chevron(Vector2(x + 437, 141), 10, MUTED)


func _move_hint(center: Vector2, projection: Dictionary, color: Color) -> void:
	var right: bool = projection.to > projection.from
	var direction := 1 if right else -1
	for side in [-1, 1]:
		var n: int = projection.to if side == direction else projection.from
		var tint := color if side == direction else MUTED
		label(str(n), Rect2(center.x + 45 * side - 16, center.y - 24, 32, 48), 28, tint, HORIZONTAL_ALIGNMENT_CENTER, mono)
	draw_set_transform(center, 0 if right else PI)
	draw_line(Vector2(-22, 0), Vector2(20, 0), color, 3)
	chevron(Vector2(16, 0), 10, color)
	draw_set_transform(Vector2.ZERO)


func _hint() -> String:
	if state.message == "stale_revision":
		return "차례가 바뀌었습니다. 명령을 다시 선택하세요."
	if _show_lock_reason():
		return "제압 불가   ·   바로 앞 차례에 아리아의 약점 관측이 필요합니다."
	if state.projection.has("target"):
		var p: Dictionary = state.projection
		return "예상 순서   /   %s  %d번에서 %d번으로 이동   ·   확정 시 조작권 1회 사용" % [NAMES[p.target], p.from, p.to]
	if not state.selected.is_empty():
		return "선택한 명령   /   %s     ·     %s" % [ACTIONS[state.selected][0], ACTIONS[state.selected][1]]
	match state.actor:
		"lucid":
			if state.revision > 0:
				return "워든의 폐쇄 예정 위치를 확인하고 명령을 선택하세요."
			return "대피 완료 안내와 달리 격리문 너머에서 구조 신호가 감지됩니다."
		"aria":
			if state.order.find("warden") < state.order.find("raven"):
				return "다음 차례는 워든입니다. 레이븐이 행동하기 전에 격리문이 닫힙니다."
			return "약점을 관측하면 바로 다음 차례의 레이븐이 제압할 수 있습니다."
	return "약점이 드러났습니다. 지금 워든의 폐쇄 명령을 막을 수 있습니다."


func _show_lock_reason() -> bool:
	return state.selected.is_empty() and state.disabled_reasons.get("suppress") == "not_after_observe"


func _actions() -> void:
	var accent: Color = ACCENTS[state.actor]
	draw_rect(Rect2(63, 852, 6, 157), accent)
	label("YOUR TURN", Rect2(95, 848, 235, 40), 22, accent, HORIZONTAL_ALIGNMENT_LEFT, mono)
	label(NAMES[state.actor], Rect2(91, 885, 249, 79), 52, PAPER, HORIZONTAL_ALIGNMENT_LEFT, heavy)
	label(ROLES[state.actor], Rect2(95, 967, 248, 48), 24, MUTED)
	var alert := _show_lock_reason()
	label(_hint(), Rect2(356, 822, 1500, 49), 24, DANGER if alert else (MINT if state.selected else PAPER))
	for i in state.choices.size():
		var action: String = state.choices[i]
		var button: Button = buttons["pick%d" % i]
		var box := button.get_rect()
		var pos := box.position
		var selected: bool = action == state.selected
		var locked: bool = state.disabled_reasons.has(action)
		var tint := MUTED if locked else (MINT if selected else PAPER)
		var edge := MINT if selected else (MUTED if button.is_hovered() and not locked else RULE)
		slab(box, Color("#173935") if selected else PANEL, 14, edge)
		slab(Rect2(pos + Vector2(22, 19), Vector2(38, 36)), tint, 4)
		label(str(i + 1), Rect2(pos + Vector2(22, 19), Vector2(38, 36)), 25, NIGHT, HORIZONTAL_ALIGNMENT_CENTER, mono)
		label("잠김" if locked else ACTIONS[action][2], Rect2(pos + Vector2(78, 15), Vector2(box.size.x - 101, 42)), 21,
				DANGER if locked else (MINT if selected else MUTED), HORIZONTAL_ALIGNMENT_RIGHT)
		label(ACTIONS[action][0], Rect2(pos + Vector2(19, 55), Vector2(box.size.x - 35, 52)), 32, tint, HORIZONTAL_ALIGNMENT_LEFT, heavy)
		label("약점 관측 필요" if locked else ACTIONS[action][1], Rect2(pos + Vector2(22, 105), Vector2(box.size.x - 32, 41)), 22, MUTED)
	_command_face("cancel", "취소", "ESC")
	_command_face("confirm", "명령 확정", "ENTER")


func _command_face(id: String, title: String, shortcut: String) -> void:
	var button: Button = buttons[id]
	var box := button.get_rect()
	var primary := id == "confirm"
	var muted := Color("#a8bbc5")
	var tint := muted if button.disabled else (NIGHT if primary else PAPER)
	var fill := Color("#14232c") if button.disabled else (MINT if primary else PANEL)
	if button.is_hovered() and not button.disabled:
		fill = fill.lightened(0.15)
	slab(box, fill, 14, RULE if button.disabled else MINT)
	label(title, Rect2(box.position + Vector2(0, 32), Vector2(box.size.x, 57)), 31, tint, HORIZONTAL_ALIGNMENT_CENTER, heavy)
	label(shortcut, Rect2(box.position + Vector2(0, 91), Vector2(box.size.x, 36)), 22, tint, HORIZONTAL_ALIGNMENT_CENTER, mono)


func _result() -> void:
	var win: bool = state.outcome == "win"
	var color := MINT if win else DANGER
	var log_titles := PackedStringArray()
	for item in state.log:
		log_titles.append(ACTIONS[item.action][0])
	var explanation := "레이븐이 워든을 제압해 격리문이 열렸습니다."
	if not win:
		if state.log[0].action == "pass":
			explanation = "워든이 레이븐보다 먼저 격리문을 닫았습니다."
		elif state.log[1].action != "observe":
			explanation = "약점 관측이 없어 제압을 사용할 수 없었습니다."
		else:
			explanation = "일반 공격으로는 워든의 폐쇄 명령을 막을 수 없습니다."
	draw_rect(Rect2(63, 853, 6, 174), color)
	label("구조 성공" if win else "구조 실패", Rect2(95, 844, 350, 93), 56, color, HORIZONTAL_ALIGNMENT_LEFT, heavy)
	label("OP. 01   /   END", Rect2(102, 951, 315, 52), 23, MUTED, HORIZONTAL_ALIGNMENT_LEFT, mono)
	label(explanation, Rect2(453, 859, 925, 84), 31, PAPER, HORIZONTAL_ALIGNMENT_LEFT, heavy)
	label("  >  ".join(log_titles), Rect2(453, 951, 925, 54), 24, MUTED)
	var box: Rect2 = buttons.retry.get_rect()
	slab(box, PAPER if buttons.retry.is_hovered() else MINT, 18)
	label("재도전     [ R ]", box, 32, NIGHT, HORIZONTAL_ALIGNMENT_CENTER, heavy)
