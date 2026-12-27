@tool
extends EditorPlugin

const _MAX_READY_WAIT_SEC := 60.0
const _MAX_FIND_ATTEMPTS := 30
const _RETRY_DELAY_SEC := 0.1
const _BUILD_LOG := (
	"[AutoBuildCSharp] C# assembly not found. "
	+ "Triggered automatic project build."
)
const _BUILD_WARNING := (
	"C# project is not built yet. Opening scenes with [Tool] scripts "
	+ "before building may cause errors. "
	+ "Please click the Build button (Alt+B) first."
)

enum _State { IDLE, WAITING_READY, TRIGGERING }

var _state := _State.IDLE
var _wait_sec := 0.0
var _ready_wait_sec := 0.0
var _find_attempts := 0


func _enter_tree() -> void:
	_reset_state()
	if DisplayServer.get_name() == "headless":
		return
	if _has_built_assembly():
		return

	_state = _State.WAITING_READY
	_wait_sec = 0.0
	set_process(true)


func _exit_tree() -> void:
	_reset_state()


func _reset_state() -> void:
	_state = _State.IDLE
	_wait_sec = 0.0
	_ready_wait_sec = 0.0
	_find_attempts = 0
	set_process(false)


func _process(delta: float) -> void:
	if _state == _State.IDLE:
		set_process(false)
		return
	if _has_built_assembly():
		_reset_state()
		return

	if _state == _State.WAITING_READY:
		_step_wait_ready(delta)
		return

	_wait_sec -= delta
	if _wait_sec > 0.0:
		return
	_step_trigger_build()


func _has_built_assembly() -> bool:
	var assembly_name := _resolve_assembly_name()
	if assembly_name.is_empty():
		return false

	var bin_dir := "res://.godot/mono/temp/bin"
	var debug_dll := "%s/Debug/%s.dll" % [bin_dir, assembly_name]
	var editor_dll := "%s/Editor/%s.dll" % [bin_dir, assembly_name]
	return (
		FileAccess.file_exists(debug_dll)
		or FileAccess.file_exists(editor_dll)
	)


func _resolve_assembly_name() -> String:
	var raw_setting: Variant = ProjectSettings.get_setting(
		"dotnet/project/assembly_name",
		""
	)
	var setting := str(raw_setting).strip_edges()
	if not setting.is_empty():
		return setting

	var dir := DirAccess.open("res://")
	if dir != null:
		for file_name in dir.get_files():
			if file_name.ends_with(".csproj"):
				return file_name.get_basename()

	var app_name: Variant = ProjectSettings.get_setting(
		"application/config/name",
		""
	)
	return str(app_name).strip_edges()


func _step_wait_ready(delta: float) -> void:
	var base_control := EditorInterface.get_base_control()
	var ui_ready: bool = (
		base_control != null and base_control.is_visible_in_tree()
	)
	var fs := EditorInterface.get_resource_filesystem()
	var fs_idle: bool = fs == null or not fs.is_scanning()
	if ui_ready and fs_idle:
		_state = _State.TRIGGERING
		_wait_sec = 0.0
		_find_attempts = 0
		_step_trigger_build()
		return

	_ready_wait_sec += delta
	if _ready_wait_sec >= _MAX_READY_WAIT_SEC:
		_reset_state()


func _step_trigger_build() -> void:
	if _trigger_build_target():
		print(_BUILD_LOG)
		return

	_find_attempts += 1
	if _find_attempts >= _MAX_FIND_ATTEMPTS:
		_reset_state()
		if not _has_built_assembly():
			push_warning(_BUILD_WARNING)
		return
	_wait_sec = _RETRY_DELAY_SEC


func _trigger_build_target() -> bool:
	var parent := get_parent()
	if parent != null:
		for sibling in parent.get_children(true):
			if sibling.has_method(&"BuildProjectPressed"):
				_reset_state()
				sibling.call(&"BuildProjectPressed")
				return true

	var base_control := EditorInterface.get_base_control()
	if base_control == null:
		return false

	var stack: Array[Node] = [base_control]
	while not stack.is_empty():
		var node: Node = stack.pop_back()
		if node.has_method(&"BuildProject"):
			var ongoing: Variant = node.get(&"IsBuildingOngoing")
			if ongoing is bool and ongoing:
				_reset_state()
				return true
			_reset_state()
			node.call(&"BuildProject")
			return true
		for child in node.get_children(true):
			stack.push_back(child)

	var button := _find_runbar_build_button(base_control)
	if button != null and not button.disabled:
		_reset_state()
		button.pressed.emit()
		return true

	return false


func _find_runbar_build_button(base_control: Control) -> Button:
	var build_icon: Texture2D = null
	if base_control.has_theme_icon("BuildCSharp", "EditorIcons"):
		build_icon = base_control.get_theme_icon(
			"BuildCSharp",
			"EditorIcons"
		)

	var stack: Array[Node] = [base_control]
	while not stack.is_empty():
		var node: Node = stack.pop_back()
		if node.get_class() == "Button":
			var button := node as Button
			if button.theme_type_variation == &"RunBarButton":
				var has_icon: bool = (
					build_icon != null and button.icon == build_icon
				)
				var has_tip: bool = button.tooltip_text.begins_with(
					"Build C# project"
				)
				if has_icon or has_tip:
					return button
		for child in node.get_children(true):
			stack.push_back(child)
	return null
