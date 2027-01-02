extends SceneTree

# Offline export of the existing stand-ins. Each cell has its original 320x480 pivot space.
const CELL := Vector2i(640, 960)
const OUTPUT := "res://Unity/Assets/Reorder/Resources/Reorder/motion.png"

func parts(actor: String, expected: int) -> Array[String]:
    var xml := FileAccess.get_file_as_string("res://art/standins/" + actor + ".svg")
    var sections := xml.left(xml.rfind("</g>")).split("<!--")
    var result: Array[String] = []
    assert(sections.size() == expected + 1, "Check SVG layer markers for " + actor)
    for i in range(1, sections.size()):
        result.append(sections[i].split("-->", true, 1)[1].strip_edges())
    return result

func _initialize() -> void:
    var lucid := parts("lucid", 8)
    var aria := parts("aria", 9)
    var raven := parts("raven", 9)
    var guard := parts("warden", 9)
    var sword := raven[4].split("\n", false)
    assert(sword.size() == 6, "Check Raven's scabbard and grip")
    var cells := [
        "".join(lucid.slice(0, 6)), lucid[6] + lucid[7],
        "".join(aria.slice(1, 8)), aria[8], aria[0],
        raven[0], raven[1], raven[2] + raven[3] + raven[7],
        "".join(sword.slice(0, 3)), "".join(sword.slice(3)) + raven[5], raven[6], raven[8],
        guard[0] + guard[1], guard[2] + guard[3] + guard[5], guard[4], guard[6] + guard[7] + guard[8]
    ]
    var atlas := Image.create(CELL.x * 4, CELL.y * 4, false, Image.FORMAT_RGBA8)
    var prefix := '<svg xmlns="http://www.w3.org/2000/svg" width="320" height="480" viewBox="0 0 320 480"><g stroke-linejoin="round" stroke-linecap="round">'
    for i in cells.size():
        var layer := Image.new()
        if layer.load_svg_from_string(prefix + cells[i] + "</g></svg>", 2.0) != OK or layer.get_used_rect().has_area() == false:
            push_error("Failed to render motion layer %d" % i)
            quit(1)
            return
        atlas.blit_rect(layer, Rect2i(Vector2i.ZERO, CELL), Vector2i(i % 4, floori(i / 4.0)) * CELL)
    var args := OS.get_cmdline_user_args()
    var target := args[0] if args.size() == 1 else OUTPUT
    var status := atlas.save_png(target)
    if status == OK:
        print("PASS motion atlas: 16 body layers, ", atlas.get_size())
    quit(status)
