# Building Monkey Nightmare for Quest

This source distribution targets **Unity 2022.3.62f3** and **Meta Quest 2, Quest 3 and Quest 3S**. The export path is `Builds/MonkeyNightmare.apk` relative to the project directory. The authoring environment lacked a Unity installation, an activated editor license, Android Build Support and Quest hardware. The APK, device compatibility, controller and optical hand interaction, frame timing and Unity import still require verification.

## Editor export

1. Install [Unity 2022.3.62f3](https://unity.com/releases/editor/archive) through Unity Hub with **Android Build Support**, **Android SDK & NDK Tools** and **OpenJDK**. Use an activated editor and the Hub-supplied external tools. This project targets SDK 34 with minimum API 29. Check that Android SDK Platform 34 is installed.
2. Extract the project into a writable folder. Open the directory containing `Assets`, `Packages` and `ProjectSettings`. Allow the first package restore and Gradle dependency download. The installed game runs offline.
3. Open `Assets/Scenes/Mines.unity`. The scene contains the game driver. The map, player and interactive objects are created on Play. Standalone Editor Play uses the desktop controls in the main guide. Android initializes OpenXR automatically.
4. Choose **Mines → Build Quest APK**. The command switches to Android if needed. If Unity asks to restart after importing packages, accept and run the command again. For a manual platform switch, use **File → Build Settings → Android → Switch Platform**.
5. Confirm the Console reports a successful build and APK check. To recheck an existing export, use **Mines → Check built APK**. This checks the archive for a manifest, DEX, ARM64 Unity, IL2CPP and OpenXR libraries plus the Quest VR and hand-tracking declarations. It does not check device behavior.

Unity uses its local Android debug signing key by default. Keep the same package ID and signing key when updating a sideloaded installation. A different key can prevent in-place updates. Uninstalling or clearing app data removes the local save.

## Command line

Close any Editor instance that has this project open. Set `UNITY_EDITOR` to the full path to the licensed Unity executable. Run this from the project root in a POSIX shell.

```sh
"$UNITY_EDITOR" -batchmode -quit -buildTarget Android -projectPath "$PWD" \
  -executeMethod Mines.QuestBuild.Build -logFile "$PWD/quest-build.log"
```

The PowerShell equivalent uses an environment variable with the same name.

```powershell
& $env:UNITY_EDITOR -batchmode -quit -buildTarget Android -projectPath $PWD.Path -executeMethod Mines.QuestBuild.Build -logFile "$PWD/quest-build.log"
```

If a first-time package change needs a separate import, run the command once without `-executeMethod Mines.QuestBuild.Build`, then run the complete build command. An unsuccessful build or a missing required APK entry reports a build failure.

## Set up and verify the headset

Enable Developer Mode for the headset through Meta's supported developer setup. Connect via USB and accept the headset's USB debugging prompt. With Android SDK platform tools and build tools available on your PATH, run the following commands from the project root.

```sh
apksigner verify --verbose Builds/MonkeyNightmare.apk
adb devices
adb install -r Builds/MonkeyNightmare.apk
```

Open **Library → Unknown Sources → Monkey Nightmare**. The application ID is `com.forgottenmines.monkeynightmare`. Only approve USB debugging from a trusted machine. If multiple devices are connected, select the headset with `adb -s SERIAL install -r Builds/MonkeyNightmare.apk`.

## What the build configures

- The source XR assets in `Assets/XR` bind OpenXR Plug-in 1.17.1 to the Android target through XR Plug-in Management 4.6.1. XR Hands 1.8.1 supplies the hand tracking subsystem. Input System 1.14.2 handles desktop input. Use **Input System Package (New)** as the active input backend.
- The Meta Quest feature sets the VR launch category, head tracking and supported device list. The device strings used by this OpenXR package are `quest2`, `eureka` and `quest3s`. The Oculus Touch and Meta Quest Touch Plus profiles cover the bundled controllers. XR Hands adds the optional hand tracking declaration and permission through its Android build hook.
- The export uses IL2CPP for ARM64, Vulkan, linear color, landscape left, single-pass instanced stereo with multiview, 2× MSAA, multithreaded rendering, a 72 Hz physics step and no realtime shadows. The built-in pipeline keeps the scene's fog and runtime shader variants. Editable launcher artwork lives in `ArtSource/Helmet.svg`. The flattened and two adaptive layers live in `Assets/Art`.
- **Mines → Apply Quest settings** reapplies these build overrides on the Android target. The export already runs this step. If OpenXR validation fails after changing packages, review **Project Settings → XR Plug-in Management → Project Validation** on the Android tab. Retain the package versions in `Packages/manifest.json` for the supplied feature settings.

## Device acceptance checklist

Test in a clear guardian area, starting at low speed. Repeat on each target model.

- Check that both eyes show the same world geometry with correct stereo depth. Verify the wrist display, menu text and mirror in each eye. Recenter and confirm that floor height and hand position still agree with the physical space.
- Push from the floor, brace on a wall, climb and release. Check the limits of arm reach, controller vibration on rock strikes and switch to optical tracking with both controllers set down. Restore controller tracking and resume after headset sleep.
- On a fresh save, mine a starting deposit, collect the drop, sell it at the station, spend money and reopen the game offline. Verify the wallet, backpack, equipment and progression persist. Exercise each mode and the private testing controls.
- Profile the busiest rooms, mirror, simultaneous mining effects and monster encounters in a sustained session. Use Meta Quest Developer Hub or OVR Metrics Tool to inspect app frame rate, CPU/GPU time, missed frames and thermals. At 72 Hz the budget is **13.89 ms per frame**. Treat 72 FPS as the performance target until measured.
