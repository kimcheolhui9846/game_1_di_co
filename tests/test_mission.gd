extends SceneTree

# Run this against the actual startup scene. No testing hooks in the game.
var mission
var failures := 0
var capture := false
var capture_dir := ""


func _initialize() -> void:
	call_deferred("_exercise")


func _check(ok: bool, description: String) -> void:
	if not ok:
		printerr("FAIL mission: ", description)
		failures += 1


func _key(code: Key, repeat := false, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = true
	event.echo = repeat
	event.ctrl_pressed = ctrl
	root.push_input(event, true)
	event = event.duplicate()
	event.pressed = false
	event.echo = false
	root.push_input(event, true)


func _click(button: Button, double := false) -> void:
	var point := root.get_final_transform() * button.get_global_rect().get_center()
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.double_click = pressed and double
		event.position = point
		event.global_position = point
		root.push_input(event)


func _capture(label: String) -> void:
	if not capture:
		return
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	_check(image.get_size() == root.size, "frame size matches window")
	_check(image.save_png(capture_dir.path_join(label + ".png")) == OK, "capture " + label)


func _controls() -> void:
	var seen := []
	for button in mission.buttons.values():
		if not button.visible:
			continue
		var bounds: Rect2 = button.get_global_rect()
		_check(Rect2(0, 0, 1920, 1080).encloses(bounds), "button on canvas " + button.name)
		for other in seen:
			_check(not bounds.intersects(other), "distinct click targets " + button.name)
		seen.append(bounds)


func _exercise() -> void:
	capture = "--capture" in OS.get_cmdline_user_args()
	# Windows may initially restrict the desktop window to its usable work area.
	if capture:
		root.borderless = true
		var wanted := Vector2i(1920, 1080) if "--1080p" in OS.get_cmdline_user_args() else Vector2i(1280, 720)
		root.size = wanted
		await process_frame
		await process_frame
		print("Requested ", wanted, " window ", root.size, " display ", DisplayServer.screen_get_size())
		_check(root.size == wanted, "requested resolution")
	var path := str(ProjectSettings.get_setting("application/run/main_scene", ""))
	if path.is_empty() or not ResourceLoader.exists(path):
		printerr("FAIL mission: no playable startup scene")
		quit(1)
		return
	mission = load(path).instantiate()
	root.add_child(mission)
	await process_frame
	await process_frame
	if capture:
		capture_dir = ProjectSettings.globalize_path("res://.godot/review-%dx%d" % [root.size.x, root.size.y])
		DirAccess.make_dir_recursive_absolute(capture_dir)
		print("Rendered ", root.size, " in ", capture_dir)
	_check(mission.size.is_equal_approx(Vector2(1920, 1080)), "1920 logical canvas")
	for letter in "격리문구조약점관측워든루시드아리아레이븐폐쇄":
		_check(mission.body_font.has_char(letter.unicode_at(0)), "Korean font " + letter)
	_controls()
	var first: Dictionary = mission.turns.view()
	var briefing: String = mission._hint()
	_key(KEY_ENTER)
	_key(KEY_1, true)
	_check(mission.turns.view() == first, "unstaged Enter and echo are inert")
	await _capture("01-start")
	_click(mission.buttons.pick0)
	_check(mission.turns.view().selected == "delay", "mouse picked delay")
	_check(mission.turns.view().projection.order[3] == "warden", "warning moves with Warden")
	await _capture("02-delay")
	_click(mission.buttons.cancel)
	_check(mission.turns.view() == first, "mouse cancel")
	_key(KEY_2)
	_check(mission.turns.view().projection.target == "raven", "bypass targets Raven")
	await _capture("03-bypass")
	_key(KEY_ESCAPE)
	_check(mission.turns.view() == first, "keyboard cancel")
	_key(KEY_1)
	_click(mission.buttons.confirm)
	_click(mission.buttons.confirm, true)
	_key(KEY_ENTER)
	_check(mission.turns.view().actor == "aria", "double confirm never plays next turn")
	await _capture("04-aria")
	_key(KEY_1)
	_key(KEY_ENTER)
	_check(mission.turns.view().actor == "raven", "Raven's turn")
	await _capture("05-mark")
	_key(KEY_1)
	_key(KEY_ENTER)
	_check(mission.turns.view().outcome == "win", "winning route")
	_controls()
	_key(KEY_ENTER)
	_check(mission.turns.view().outcome == "win", "Enter does not restart")
	_key(KEY_R, false, true)
	_check(mission.turns.view().outcome == "win", "modified shortcuts do not restart")
	_key(KEY_R)
	await create_timer(0.65).timeout
	_check(mission.turns.view().log.is_empty() and mission.platform.aperture == 0.0, "restart interrupts door tween")
	_check(mission._hint() != briefing, "retry skips the initial briefing")

	# Use physical button coordinates for a full rescue and retry.
	for index in [1, 0, 0]:
		_click(mission.buttons["pick%d" % index])
		_click(mission.buttons.confirm)
	_check(mission.turns.view().outcome == "win", "mouse rescue")
	_click(mission.buttons.retry, true)
	_check(mission.turns.view().outcome == "win", "double click cannot dismiss the result")
	await create_timer(0.65).timeout
	_check(mission.platform.aperture > 0.99, "door opens for survivors")
	await _capture("06-win")
	_click(mission.buttons.retry)
	_check(mission.turns.view().actor == "lucid", "mouse retry")

	for route in [[3, 1], [3, 2], [1, 2, 2], [1, 1, 2], [1, 1, 1], [2, 2, 2], [2, 1, 2], [2, 1, 1]]:
		for index in route:
			_controls()
			if route[0] == 3 and mission.turns.view().actor == "aria":
				_check("워든" in mission._hint(), "passing warns that Warden acts before Raven")
			if mission.turns.view().actor == "raven" and mission.turns.view().disabled_reasons.has("suppress"):
				_check(mission.buttons.pick0.mouse_default_cursor_shape == Control.CURSOR_ARROW, "no action cursor on locked choice")
				_key(KEY_2)
				_check("일반 공격" in mission._hint(), "locked suppress does not hide selected attack")
				_key(KEY_1)
				_key(KEY_ENTER)
				_check(mission.turns.view().actor == "raven" and mission.turns.view().selected == "", "disabled suppress disarms")
				if route[0] == 1:
					await _capture("07-disabled")
			_key([KEY_1, KEY_2, KEY_3][index - 1])
			_key(KEY_ENTER)
		var expected := "win" if route.size() == 3 and route.back() == 1 else "loss"
		_check(mission.turns.view().outcome == expected, "route " + str(route))
		if route == [3, 1]:
			await create_timer(0.65).timeout
			_check(mission.platform.aperture < -0.99, "door locks after closure")
			await _capture("08-loss")
		_key(KEY_R)
		_check(mission.turns.view().charge == 1 and mission.turns.view().actor == "lucid", "retry")
	if failures == 0:
		print("PASS mission: 8 routes, mouse, keyboard, preview, invalid action, layout and restart")
	quit(0 if failures == 0 else 1)
