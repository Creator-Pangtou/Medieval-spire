@tool
extends EditorPlugin

# The retail engine supplies SpineSprite, the merchant/rest scripts and selection reticle.
# Converting these scenes to .scn in stock Godot would discard those dependencies.
class TrainerScenes extends EditorExportPlugin:
    func _get_name() -> String:
        return "TrainerScenes"

    func _export_begin(_features, _debug, _path, _flags):
        for name in ["trainer_merchant", "trainer_rest_site"]:
            var data = FileAccess.get_file_as_bytes("res://addons/trainer_scenes/" + name + ".tscn.txt")
            if data.is_empty():
                push_error("Missing trainer scene " + name)
                continue
            add_file("res://StS2Mod/trainer/scenes/" + name + ".tscn", data, false)

var exporter = TrainerScenes.new()

func _enter_tree():
    add_export_plugin(exporter)

func _exit_tree():
    remove_export_plugin(exporter)
