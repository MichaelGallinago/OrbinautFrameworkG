**Welcome to the Orbinaut Framework G documentation!**

This documentation is for **Orbinaut Framework G**, the Godot 4 (.NET) C# port of Orbinaut Framework 2.1.

# About

Orbinaut Framework is the ultimate solution for creating an accurate classic-style Sonic game. While that is its primary focus, Orbinaut is flexible enough to be adapted for non-Sonic platformers as well. The framework offers a range of custom systems, from animation to tile collision handling, rendering, culling, input rebinding, and network co-op.

**Important:** this wiki will NOT teach you how to use Godot or C#. We assume you already have basic C# programming knowledge and are already familiar with Godot itself. If you're not, we highly recommend spending a few days learning and solidifying the following topics:
- [C# Basics in Godot](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html)
- [Nodes and Scenes](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html)
- [Overridable Functions & Lifecycle](https://docs.godotengine.org/en/stable/tutorials/scripting/overridable_functions.html)
- [Resources](https://docs.godotengine.org/en/stable/tutorials/scripting/resources.html)
- [Using TileMaps](https://docs.godotengine.org/en/stable/tutorials/2d/using_tilemaps.html)
- [Viewports](https://docs.godotengine.org/en/stable/tutorials/rendering/viewports.html)
- [C# Documentation](https://learn.microsoft.com/en-gb/dotnet/csharp/)

# Getting Started

**Note:** this process is not required for a playable build; it applies only to the Godot project itself.

Orbinaut Framework G is designed to work with **[Godot 4.8+ (.NET edition)](https://godotengine.org/download/archive/4.8-stable/)** and the **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)**. Compatibility with other versions is neither supported nor guaranteed.

1. Open `OrbinautFrameworkG/project.godot` in Godot (.NET) and wait for the initial asset import to finish (or run `godot --headless --import --path OrbinautFrameworkG`) before launching the project from an IDE.
2. Build the C# solution (`OrbinautFrameworkG.slnx`) so the Roslyn source generators emit the generated partial classes. On a fresh clone opened in the Godot editor, the editor-only GDScript plugin `OrbinautFrameworkG/addons/auto_build_csharp` automatically triggers this initial build if the compiled assembly is missing.

Once you start your actual development, rename the project before distributing builds. Using the default project name (`Orbinaut Framework G` / `com.orbinaut.frameworkg`) can cause configuration and `user://` save data conflicts with other projects based on Orbinaut that haven't been renamed. To do this:
- Update `application/config/name` in `OrbinautFrameworkG/project.godot`
- Update `AssemblyName` in `OrbinautFrameworkG/OrbinautFrameworkG.csproj` (and `project/assembly_name` in `OrbinautFrameworkG/project.godot`)
- Update package and bundle identifiers in `OrbinautFrameworkG/export_presets.cfg`
