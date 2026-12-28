extends Control

const PAPER = Color("#eef6f6")
const MUTED = Color("#bed0d6")
const MINT = Color("#76f2d0")
const DANGER = Color("#ff9858")
const NIGHT = Color("#091219")
const PANEL = Color("#12212b")
const RULE = Color("#344953")
const NAMES = {"lucid": "루시드", "aria": "아리아", "raven": "레이븐", "warden": "워든"}
const ACCENTS = {"lucid": MINT, "aria": Color("#ceb8ff"), "raven": Color("#ffd284"), "warden": DANGER}

var body_font := _system_font(["Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo"], 600)
var heavy := _system_font(["Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo"], 750)
var mono := _system_font(["Consolas", "Cascadia Mono", "DejaVu Sans Mono"], 600)
var display := _system_font(["Bahnschrift", "Arial", "DejaVu Sans"], 800)


func _system_font(families: PackedStringArray, weight: int) -> SystemFont:
	var font := SystemFont.new()
	font.font_names = families
	font.font_weight = weight
	return font


func label(text: String, box: Rect2, px: int, color := PAPER, align := HORIZONTAL_ALIGNMENT_LEFT, font: Font = null) -> void:
	if font == null:
		font = body_font
	var y := box.get_center().y + (font.get_ascent(px) - font.get_descent(px)) / 2.0
	draw_string(font, Vector2(box.position.x, roundf(y)), text, align, box.size.x, px, color)


func slab(box: Rect2, color: Color, cut := 12.0, border := Color.TRANSPARENT) -> void:
	var a := box.position
	var b := box.end
	var points := PackedVector2Array([a, Vector2(b.x - cut, a.y), Vector2(b.x, a.y + cut),
			b, Vector2(a.x + cut, b.y), Vector2(a.x, b.y - cut)])
	draw_colored_polygon(points, color)
	if border.a > 0:
		points.append(a)
		draw_polyline(points, border, 2.0, true)


func chevron(at: Vector2, radius: float, color: Color, width := 3.0) -> void:
	draw_polyline(PackedVector2Array([at + Vector2(-radius * 0.55, -radius),
			at + Vector2(radius * 0.45, 0), at + Vector2(-radius * 0.55, radius)]), color, width, true)


func warning(at: Vector2, color: Color) -> void:
	draw_colored_polygon(PackedVector2Array([at + Vector2(0, -15), at + Vector2(16, 13),
			at + Vector2(-16, 13)]), color)
	draw_line(at + Vector2(0, -5), at + Vector2(0, 4), NIGHT, 3.5)
	draw_circle(at + Vector2(0, 8), 1.9, NIGHT)


func crosshair(at: Vector2, size_px: float, color: Color) -> void:
	draw_arc(at, size_px, 0, TAU, 48, color, 2.4, true)
	draw_circle(at, 3, color)
	for direction in [Vector2.UP, Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT]:
		draw_line(at + direction * (size_px - 5), at + direction * (size_px + 6), color, 2.5, true)
