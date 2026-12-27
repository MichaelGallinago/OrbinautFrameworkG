# Orbinaut Framework G

## About

Orbinaut Framework G is a classic Sonic framework for Godot 4 (.NET), faithfully ported from Orbinaut Framework 2.1 (originally created for GameMaker). Built with extreme accuracy in mind, it replicates the original games' core logic and gameplay loop. Although primarily designed for creating classic Sonic games, it is also suitable for entirely original projects.

The framework is intended to work with [Godot 4.8+ (.NET edition)](https://godotengine.org/download/archive/4.8-stable/) and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Compatibility with other versions is neither supported nor guaranteed.

## What's New in Godot

- Written in C# for Godot 4, with source generators cutting down on boilerplate and keeping gameplay running fast and smoothly
- Run any stage or room straight from the Godot editor, and the framework will automatically set up everything it needs to run
- Ready to export for Windows, Linux, macOS, Android, iOS, and Web, complete with built-in touch controls and mobile screen safe areas
- Rebind keyboard, mouse, and individual gamepads right in-game
- Play co-op with up to 4 players over LAN (with automatic room discovery) or Steam (lobbies and friend invites)
- Runs smoothly on high refresh rate displays up to 600 FPS. The classic 60 FPS game feel and timing remain intact
- Pick any aspect ratio, integer window scaling, and borderless or fullscreen display modes
- Translate your game into multiple languages using `.resx` files, with everything else handled automatically
- Discord Rich Presence works right out-of-the-box in pure C#

## Sonic Features

- All gameplay objects in the framework provided by default are accurate to their Sonic 2 presentation, both code and animation-wise
- Character physics, character-to-object, and object-to-terrain collisions are faithfully recreated, delivering behaviour identical to the original games, making OF one of the most accurate classic Sonic frameworks ever made
- Four playable characters: Sonic, Tails, Knuckles, and Amy (with her Origins abilities)
- Support for multiple player objects, which can be set up to be controlled by either a CPU or a real person
- Up to 8-player support with up to 4-player splitscreen (separate screens for CPUs that can be taken under control)
- The ability to customise gameplay by toggling various differences between the four classic titles
- The framework offers various graphical effects you can see in the classic games, including scanline layer deformation and palette-based fade in/out

## Documentation

Documentation, answers to frequently asked questions, and framework setup are available on the [Wiki](https://github.com/MichaelGallinago/OrbinautFrameworkG/wiki)

## Updates & Support

Updates may occasionally be pushed to the repository to improve various systems, address minor oversights, bugs, inconsistencies, and other issues discovered over time. If you have any questions about the framework, feel free to use the [Discussions](https://github.com/MichaelGallinago/OrbinautFrameworkG/discussions) tab. Please, do not use it for bug reports!

## Terms of Use

- For fangames: non-profitable, as always
- For original IPs: [MIT License](LICENSE.md) (source code only; see [Third-Party Notices](THIRD_PARTY_NOTICES.md) for third-party libraries, assets, and SDK exclusions)

Please credit us as Team Orbinaut.

#### Restrictions

Use of the framework is prohibited if you plan to use AI-generated *assets* in it. While we cannot enforce this, no support from our side will be provided in such cases

Even though the licence does not prohibit it, we kindly ask that you do not distribute modified versions of the framework. Thank you for understanding!

## Credits

- **Project Leads**: Triangly, Michael Gallinago
- **Godot C# Port**: Michael Gallinago
- **Programming**: Triangly, Michael Gallinago, techncolour
- **Boss Design & Programming**: techncolour
- **Branding & Sprite Editing**: Natufox
- **Trailer Production**: Lapper
- **Trial Stadium Zone Art**: Enrico Cartmanuel
- **Level Design**: FieryN8
- **Music**: Karl Brueggemann (*Sonicesque, Vol. II - 11 Explosive Escape*), Lu9's Music (*S3K Super Sonic (Not Sonic 4 Mix)*)
- **Special Thanks**: Lapper, Mercury, NicoCW, thevaleev, Noah N. Copeland, The Sonic 1, 2 and 3 Disassembly Community, and our followers
