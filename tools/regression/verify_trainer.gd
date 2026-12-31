extends SceneTree
func _init():
    if not ProjectSettings.load_resource_pack(OS.get_cmdline_user_args()[0]): quit(1); return
    for name in ["trainer_merchant", "trainer_rest_site"]:
        var src = FileAccess.get_file_as_string("res://StS2Mod/trainer/scenes/" + name + ".tscn")
        if not src.contains("SpineSprite") or not src.contains("res://src/Core/Nodes/"):
            push_error("Invalid runtime scene: " + name)
            quit(30); return
    for lang in ["zhs","eng","esp","fra","zht","kor","ptb","jpn"]:
        var path = "res://StS2ModBeta/localization/" + lang + "/"
        for table in ["characters","cards","powers","monsters","relics","ancients","rest_site_ui","card_keywords"]:
            var raw = FileAccess.get_file_as_string(path + table + ".json")
            if not raw.contains("TRAINERMOD-" if table != "rest_site_ui" else "OPTION_TRAINER_LEGION"):
                push_error("Missing trainer strings: " + path + table)
                quit(31); return
    # Game over outside combat calls SetAnimation("die") on a fresh skeleton.
    var trainer = JSON.parse_string(FileAccess.get_file_as_string("res://StS2Mod/trainer/trainer/trainer.spine-json"))
    if not trainer or trainer.get("animations", {}).get("die", {}).is_empty():
        push_error("Missing trainer game-over animation: die")
        quit(18); return
    var whistle = load("res://StS2Mod/trainer/sounds/trainer_select.wav") as AudioStreamWAV
    if not whistle or whistle.loop_mode != AudioStreamWAV.LOOP_DISABLED or not is_equal_approx(whistle.get_length(), 2.5):
        quit(16); return
    print("Trainer select whistle: ", whistle.get_length(), " s")
    var growl = load("res://StS2Mod/trainer/sounds/trainer_transition.wav") as AudioStreamWAV
    if not growl or growl.loop_mode != AudioStreamWAV.LOOP_DISABLED or not is_equal_approx(growl.get_length(), 1.1):
        quit(17); return
    print("Trainer wolf growl: ", growl.get_length(), " s")
    var transition = load("res://StS2Mod/trainer/transitions/trainer.tres") as ShaderMaterial
    if not transition or not transition.shader or transition.get_shader_parameter("threshold") != 0.0:
        quit(15); return
    var power_icons = [
        "shared_harvest_trainer_power", "scars_trainer_power",
        "front_rank_power", "middle_rank_power", "back_rank_power",
        "all_out_attack_strength_power", "bear_command_power", "bloodthirst_trainer_power", "effortless_trainer_power", "elephant_command_power", "take_cover_trainer_power", "fervor_power", "flash_trap_trainer_power", "forelimb_power", "forest_deal_trainer_power", "fox_command_power", "hands_on_trainer_power", "hawk_command_power", "ice_trap_strength_power", "lion_command_power", "muster_active_power", "muster_trainer_power", "nature_trainer_power", "next_turn_tangled_power", "passive_income_trainer_power", "primal_form_power", "allosaurus_power", "pteranodon_power", "diplodocus_power", "pursuit_power", "rabbit_command_power", "rat_command_power", "reflex_trainer_power", "scavenge_trainer_power", "set_traps_trainer_power", "stitched_command_power", "stone_toss_power", "swift_orders_power", "trap_master_trainer_power", "turtle_command_power", "watch_fire_power", "wolf_command_power"
    ]
    for power_name in power_icons:
        for prefix in ["", "big/"]:
            var path = "res://StS2Mod/trainer/images/powers/" + prefix + power_name + ".png"
            var tex = load(path) as Texture2D
            var size = 64 if prefix == "" else 256
            if not tex or tex.get_size() != Vector2(size, size):
                push_error("Missing or incorrectly sized power: " + path)
                quit(25); return
    print("Power icons verified: ", power_icons.size(), " pairs")
    for relic in ["bone_whistle", "bone_horn", "giant_collar", "silver_bell_trainer", "tinder_trainer", "honeydew_trainer", "eye_patch_trainer", "spear_trainer", "bait_trainer"]:
        for part in [relic, relic + "_outline", "big/" + relic]:
            var icon = load("res://StS2Mod/trainer/images/relics/" + part + ".png")
            var side = 256 if part.begins_with("big/") else 128
            if not icon or icon.get_size() != Vector2(side, side): quit(12); return
            print(part, " ", icon.get_size())
    for beast in ["trainer","wolf","fox","hawk","rabbit","rat","bear","lion","elephant","turtle","stitched","allosaurus","pteranodon","diplodocus"]:
        for ext in [".atlas",".spine-json"]:
            if not FileAccess.file_exists("res://StS2Mod/trainer/" + beast + "/" + beast + ext): quit(32); return
    for lang in ["zhs","eng","esp","fra","zht","kor","ptb","jpn","rus"]:
        var root_path = "res://StS2Mod/localization/" + lang + "/"
        var names = JSON.parse_string(FileAccess.get_file_as_string(root_path + "monsters.json"))
        var entries = JSON.parse_string(FileAccess.get_file_as_string(root_path + "cards.json"))
        for species in ["ALLOSAURUS","PTERANODON","DIPLODOCUS"]:
            var key_prefix = "TRAINERMOD-" + species
            if names.get(key_prefix + "_MODEL.name", "").is_empty() or entries.get(key_prefix + "_ANCIENT.description", "").is_empty():
                quit(43); return
    print("Ancient Beast codex entries verified in 9 languages")
    for id in ["allosaurus", "pteranodon", "diplodocus"]:
        var dir = "res://StS2Mod/trainer/" + id + "/"
        var skeleton = JSON.parse_string(FileAccess.get_file_as_string(dir + id + ".spine-json"))
        if not load(dir + "page.png") or not skeleton: quit(40); return
        for clip in ["idle_loop", "attack", "cast", "hurt", "death"]:
            if not skeleton.animations.has(clip): quit(41); return
    for asset in ["wolf.atlas", "wolf.spine-json"]:
        if not FileAccess.file_exists("res://StS2Mod/trainer/wolf/" + asset): quit(10); return
    for image in ["wolf", "strike", "howl"]:
        if not load("res://StS2Mod/trainer/wolf/images/" + image + ".png"): quit(11); return
    for entry in ["card_portraits/trainer/strike_trainer","card_portraits/trainer/defend_trainer","charui/trainer/big_energy","charui/trainer/text_energy","charui/trainer/energy_counter","charui/trainer/beast_team"]:
        var tex = load("res://StS2Mod/trainer/images/" + entry + ".png")
        if not tex or tex.get_width() <= 0: quit(2); return
        print(entry," ",tex.get_size())
    var scene = load("res://StS2Mod/trainer/scenes/energy_counter_trainer.tscn")
    if not scene: quit(3); return
    var n = scene.instantiate()
    if not n.get_node("Layers/Orb").texture or not n.get_node("Label"): quit(4); return
    var icons = "res://StS2Mod/trainer/images/charui/trainer/"
    var source = load(icons + "text_energy.png").get_image()
    var inline_icon = load(icons + "text_energy.res")
    if not inline_icon or inline_icon.get_size() != Vector2(24, 24): quit(13); return
    var pixels = inline_icon.get_image()
    var tint = n.get_node("Layers/Orb").self_modulate
    for y in pixels.get_height():
        for x in pixels.get_width():
            var expected = (source.get_pixel(x, y) * tint).clamp()
            var actual = pixels.get_pixel(x, y)
            if actual.a != expected.a or Vector3(actual.r, actual.g, actual.b).distance_to(Vector3(expected.r, expected.g, expected.b)) > 1.733 / 255.0:
                print("Inline icon mismatch: ", actual, " vs ", expected)
                quit(14); return
    print("Inline energy tint: ", tint)
    n.free()
    var bg = load("res://StS2Mod/trainer/scenes/char_select_bg_trainer.tscn")
    if not bg: quit(5); return
    var screen = bg.instantiate()
    var image = screen.get_node("Background").texture
    if not image or image.get_width() <= 0: quit(6); return
    print("Selection background: ",image.get_size())
    screen.free()
    var sizes = {"char_select":Vector2(132,195),"character_icon":Vector2(85,85),"character_icon_outline":Vector2(85,85)}
    for key in sizes:
        var icon = load("res://StS2Mod/trainer/images/char_select/trainer/" + key + ".png")
        if not icon or icon.get_size() != sizes[key]: quit(8); return
        print(key," ",icon.get_size())
    var avatar = load("res://StS2Mod/trainer/scenes/char_icon_trainer.tscn").instantiate()
    if not avatar.texture or avatar.texture.get_size()!=Vector2(512,512): quit(9); return
    avatar.free()
    var cards = OS.get_cmdline_user_args().slice(1)
    if cards.size() != 91: quit(33); return
    for required in ["shared_harvest_trainer.png", "scars_trainer.png", "call_and_response_trainer.png", "exchange_prey_trainer.png"]:
        if required not in cards: quit(33); return
    for file in cards:
        var portrait = load("res://StS2Mod/trainer/images/card_portraits/trainer/" + file)
        if not portrait or portrait.get_width() <= 0: quit(7); return
    print("Card portraits: ",cards.size())
    print("PASS")
    quit()
