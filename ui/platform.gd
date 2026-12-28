extends "res://ui/ink.gd"

# Foot anchor and scale for the current 320 x 480 stand-ins.
const CAST = {
	"lucid": [330.0, 350.0 / 434.0],
	"aria": [665.0, 370.0 / 439.0],
	"raven": [987.0, 390.0 / 446.0],
	"warden": [1652.0, 433.0 / 446.0],
}
const STAGE = Rect2(0, 212, 1920, 598)
const BACKDROP = "res://art/platform.jpg"

var portraits := {}
var background: Texture2D
var current := {}
var movement: Tween
var aperture := 0.0:
	set(value):
		aperture = value
		queue_redraw()


func _ready() -> void:
	if ResourceLoader.exists(BACKDROP):
		background = load(BACKDROP)
	for id in CAST:
		var path := "res://art/standins/%s.svg" % id
		if ResourceLoader.exists(path):
			portraits[id] = load(path)


func present(next: Dictionary) -> void:
	var previous: String = current.get("outcome", "")
	current = next
	if previous != next.outcome:
		if movement:
			movement.kill()
		aperture = 0.0
		if next.outcome != "active":
			movement = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			movement.tween_property(self, "aperture", 1.0 if next.outcome == "win" else -1.0, 0.48)
	queue_redraw()


func _draw() -> void:
	if current.is_empty():
		return
	if background:
		var scale_factor := background.get_width() / STAGE.size.x
		var source := Rect2(0, 347 * scale_factor, background.get_width(), STAGE.size.y * scale_factor)
		draw_texture_rect_region(background, STAGE, source)
	else:
		_station()
	_gate()
	for id in CAST:
		_operative(id)
	if current.actor == "raven" and current.legal_actions.has("suppress"):
		var point := Vector2(1576, 547)
		draw_circle(point, 43, Color("#bc09131b"))
		crosshair(point, 34, ACCENTS.aria)
		slab(Rect2(1504, 236, 300, 49), NIGHT, 9, ACCENTS.aria)
		label("약점 노출  /  제압 가능", Rect2(1504, 236, 300, 49), 23, ACCENTS.aria, HORIZONTAL_ALIGNMENT_CENTER)


func _station() -> void:
	# The platform stays playable with no imported background.
	draw_rect(STAGE, Color("#879fa8"))
	for i in 15:
		draw_rect(Rect2(0, 212 + i * 32, 1920, 32), Color("#d6e3dc", i / 24.0))
	for row in 3:
		var tone: Color = [Color("#91a9ac"), Color("#77929b"), Color("#51707b")][row]
		for i in 23:
			var x := i * 91 + row * 47 - 106
			var y := 260 + (i * 147 + row * 83) % 157 + 94 * row
			draw_rect(Rect2(x, y, 80, 680 - y), tone)
			draw_rect(Rect2(x + 50, y - 35, 4, 38), tone)
			draw_rect(Rect2(x + 8, y + 12, 64, 7), tone.darkened(0.1))
			for j in 5:
				draw_rect(Rect2(x + 9 + j * 13, y + 46, 4, 64), tone.lightened(0.15))
	for x in range(-600, 2000, 102):
		draw_line(Vector2(x, 673), Vector2(x + 154, 557), Color("#36505c"), 2)
		draw_line(Vector2(x + 154, 673), Vector2(x, 557), Color("#36505c"), 2)
	draw_rect(Rect2(0, 552, 1920, 12), Color("#2c414d"))
	draw_rect(Rect2(0, 649, 1920, 26), Color("#263946"))
	draw_rect(Rect2(0, 674, 1920, 136), Color("#243a47"))
	for i in 22:
		var x := i * 96 - 50
		draw_line(Vector2(x, 678), Vector2(x + (x - 960) * 0.37, 810), PANEL, 3)
	for y in [683, 707, 751, 793]:
		draw_line(Vector2(0, y), Vector2(1920, y), Color("#537180"), 2)
	for x in [45, 1150, 1480, 1860]:
		draw_rect(Rect2(x - 30, 212, 60, 469), Color("#273c48"))
		draw_rect(Rect2(x - 14, 212, 21, 459), PANEL)
		for y in [329, 478, 605]:
			draw_rect(Rect2(x - 35, y, 70, 14), Color("#152631"))
	draw_rect(Rect2(0, 212, 1920, 64), PANEL)
	for x in range(40, 1910, 362):
		draw_rect(Rect2(x, 268, 237, 4), Color("#b9dedc"))
		if x > 300:
			draw_line(Vector2(x, 269), Vector2(x + 148, 219), Color("#354a56"), 13)
	label("07   /   PLATFORM", Rect2(96, 213, 378, 55), 25, MUTED, HORIZONTAL_ALIGNMENT_LEFT, mono)


func _gate() -> void:
	var center := 1346.0
	var light := DANGER if aperture <= 0 else MINT
	var metal := Color("#263641")
	slab(Rect2(1197, 291, 298, 421), NIGHT, 30, Color("#536571"))
	slab(Rect2(1213, 308, 266, 389), metal, 22, Color("#3b505c"))
	# The live opening grows about the centre, keeping the warning lamps visible.
	var opening := 12.0 + maxf(aperture, 0) * 89.0 + minf(aperture, 0) * 12.0
	draw_rect(Rect2(1230, 338, 232, 357), Color("#cbf8ef") if aperture > 0 else Color("#ffe1ba"))
	if aperture > 0.5:
		for x in [1325, 1372]:
			var backlit := Color("#527582")
			var top := 584 if x == 1325 else 601
			draw_circle(Vector2(x, top), 10, backlit)
			slab(Rect2(x - 13, top + 10, 26, 652 - top - 10), backlit, 6)
			for side in [-1, 1]:
				draw_line(Vector2(x + side * 11, top + 15), Vector2(x + side * 19, 643), backlit, 7, true)
				draw_line(Vector2(x + side * 7, 650), Vector2(x + side * 9, 692), backlit, 10)
	for side in [-1, 1]:
		var edge: float = center + side * opening
		var width := 116.0 - opening
		var x := 1230.0 if side < 0 else edge
		draw_rect(Rect2(x, 338, width, 357), PANEL)
		draw_rect(Rect2(x + 3, 343, width - 6, 347), metal)
		draw_rect(Rect2(x + 6, 355, width - 12, 199), Color("#1b2b35"))
		for i in 6:
			draw_rect(Rect2(x + 7, 592 + i * 11, width - 14, 5), NIGHT)
		draw_line(Vector2(edge, 341), Vector2(edge, 694), light, 3)
	if aperture < -0.85:
		slab(Rect2(1220, 485, 252, 63), Color("#582617"), 8, DANGER)
		label("폐 쇄", Rect2(1220, 485, 252, 63), 35, DANGER, HORIZONTAL_ALIGNMENT_CENTER, heavy)
	var sign := "구조 통로" if current.outcome == "win" else ("진입 금지" if current.outcome == "loss" else "대피 완료")
	slab(Rect2(1213, 244, 266, 60), NIGHT, 10, light)
	label(sign, Rect2(1213, 244, 266, 60), 26, light, HORIZONTAL_ALIGNMENT_CENTER, heavy)
	for i in 3:
		draw_circle(Vector2(1324 + i * 22, 321), 5, light)
	draw_rect(Rect2(1202, 696, 288, 14), NIGHT)
	draw_rect(Rect2(center - opening, 696, opening * 2, 5), light)


func _operative(id: String) -> void:
	var x: float = CAST[id][0]
	var factor: float = CAST[id][1]
	var accent: Color = ACCENTS[id]
	var active: bool = current.actor == id
	var target: bool = current.projection.get("target") == id
	var center := Vector2(x, 735)
	var foot := center - Vector2(0, 470 * factor)
	draw_set_transform(center, 0, Vector2(1.0, 0.14))
	draw_circle(Vector2.ZERO, 148 * factor, Color(0.01, 0.04, 0.06, 0.62))
	if active or target:
		draw_arc(Vector2.ZERO, 145 * factor, 0, TAU, 80, accent, 6, true)
	draw_set_transform(Vector2.ZERO)
	if portraits.get(id):
		var box := Rect2(foot - Vector2(160 * factor, 0), Vector2(320, 480) * factor)
		var subdued: bool = id == "warden" and current.outcome == "win"
		draw_texture_rect(portraits[id], box, false, Color("#687d87") if subdued else Color.WHITE)
	else:
		draw_circle(foot + Vector2(0, 78) * factor, 43 * factor, NIGHT)
		slab(Rect2(foot + Vector2(-64, 115) * factor, Vector2(128, 183) * factor), NIGHT, 19, accent)
		for side in [-1, 1]:
			draw_line(foot + Vector2(side * 32, 275) * factor, center + Vector2(side * 52, -8), NIGHT, 37)
		if id == "warden":
			slab(Rect2(foot + Vector2(-133, 110), Vector2(105, 210)), PANEL, 14, accent)
	if active or target:
		var top := Vector2(x, foot.y - 11)
		draw_colored_polygon(PackedVector2Array([top + Vector2(-17, -17), top + Vector2(17, -17), top]), NIGHT)
		draw_colored_polygon(PackedVector2Array([top + Vector2(-11, -15), top + Vector2(11, -15), top + Vector2(0, -4)]), accent)
	var order: Array = current.projection.get("order", current.order)
	var tag := Rect2(x - 103, 750, 206, 46)
	slab(tag, accent if active else NIGHT, 8, accent if active or target else RULE)
	label("0%d" % (order.find(id) + 1), Rect2(x - 93, 750, 53, 46), 22, NIGHT if active else accent, HORIZONTAL_ALIGNMENT_CENTER, mono)
	draw_rect(Rect2(x - 30, 760, 2, 26), NIGHT if active else RULE)
	label(NAMES[id], Rect2(x - 28, 750, 129, 46), 24, NIGHT if active else PAPER, HORIZONTAL_ALIGNMENT_CENTER, heavy)
