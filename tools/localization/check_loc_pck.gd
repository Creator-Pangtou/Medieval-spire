extends SceneTree

# Usage:
#   godot --headless --script tools/localization/check_loc_pck.gd -- <path/to/mod.pck>
# Checks that the built pck exposes the jpn tables under both the resource root
# (StS2Mod) and the manifest-id alias root (StS2ModBeta).

const TABLES := [
	"cards", "powers", "relics", "spices", "characters", "card_keywords",
	"potions", "ancients", "rest_site_ui", "events", "settings_ui",
	"card_modifiers", "vow_ui", "aura_ui", "main_menu_ui",
]

const LANGS := ["jpn", "zht", "kor", "esp", "ptb", "fra"]

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		printerr("usage: -- <mod.pck>")
		quit(1)
		return
	var pck: String = args[0]
	var ok := ProjectSettings.load_resource_pack(pck)
	print("load_resource_pack: ", ok)
	if not ok:
		quit(1)
		return
	var failed := 0
	for root in ["res://StS2Mod", "res://StS2ModBeta"]:
		for lang in LANGS:
			for table in TABLES:
				var path := "%s/localization/%s/%s.json" % [root, lang, table]
				var res := load(path)
				if res is JSON:
					print("OK ", path, " (", (res.data as Dictionary).size(), " keys)")
				else:
					printerr("FAIL ", path)
					failed += 1
	if failed == 0:
		print("ALL LOCALE TABLES OK")
	quit(0 if failed == 0 else 1)
