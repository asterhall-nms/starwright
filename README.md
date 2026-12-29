<img src="application/icone/icone.svg" width="96" alt="">

# Starwright

**The save editor for No Man's Sky**

**English** | [Français](README.fr.md)

Edit your save from a clear interface, with a backup before every write.

**[Download the latest version](https://github.com/asterhall-nms/starwright/releases/latest)** (Windows, free, nothing to install)

## What it does

- **Inventories**: add, move, sort and repair items, open slots, place modules in the best spots.
- **Ships and multi-tools**: name, class, stats, module bonuses, shape. Build one part by part, with a 3D preview.
- **Corvettes**: a 3D workshop to assemble, paint and furnish them.
- **Freighter, frigates and squadron**: everything in your fleet.
- **Progress**: currencies, standings, technologies, recipes, words, rewards, stuck missions.
- **Character, companions, settlements, bases and travel.**

The app is available in 16 languages.

## Getting started

1. Close No Man's Sky.
2. Download `Starwright.zip` and unzip it wherever you like.
3. Open `Starwright.exe`. If Windows shows a warning, choose "More info", then "Run anyway": the program is not signed.
4. Make your changes, read the summary, save, then start the game.

Your antivirus blocks the file? [Here is why, and what to do](#if-your-antivirus-reacts).

## Your saves

- Nothing is written without your consent: a summary first shows what will change.
- A backup is made before every write. To go back: game closed, "Backups" page, then "Restore".
- If anything looks wrong, the write is refused and your save stays as it was.
- Your save never leaves your PC. The app only asks GitHub whether a newer version exists.

## Good to know

- Only the Steam version of the game is supported.
- Already using Starwright 1? Your settings are carried over on first launch, and your backups still work.
- Starwright works on its own. With [Asterhall](https://github.com/asterhall-nms/asterhall), it opens alongside our other tools and shares your nickname and avatar.

## If your antivirus reacts

Microsoft Defender may block Starwright, sometimes right at the download. Here is why, and what to do.

**Why?** Microsoft doesn't give the exact reason. The most likely one: our tools are recent, not downloaded much yet, and not signed, because a signing certificate costs money every year. An antivirus is more wary of what it doesn't know well, and it can be wrong. To it, every new version is an unknown file.

**What has happened so far**

- **Startuner 1.16.0** was blocked under the name `Trojan:Win32/Bearfoos.A!ml`. Microsoft examined the file, answered that it is not malware, and removed the detection.
- **Asterhall 1.0.2** was blocked under the name `Trojan:Script/Wacatac.B!ml`. I found nothing abnormal in the file, and I sent it to Microsoft on December 29, 2026. Its answer isn't known yet: this page will be updated.

Each answer from Microsoft covers only the file it examined, not other versions or other tools.

**If it happens to you**

1. Keep your antivirus on, and don't open the blocked file.
2. Make sure it came from [the official download page](https://github.com/asterhall-nms/starwright/releases/latest).
3. If you still have the file, you can [check your download](#check-your-download). This proves where it comes from, not that it is harmless.
4. [Tell me what you saw](https://github.com/asterhall-nms/starwright/issues), with the exact name of the alert and the version. If in doubt, wait for the answer before opening the file.

## Check your download

Every version carries a **GitHub attestation**. It is a proof of origin: it shows that GitHub built the file from the code on this page, and that nobody has changed it since. It does not say that the program is free of bugs or of danger.

This is optional. Install [GitHub CLI](https://cli.github.com), sign in with `gh auth login`, open a terminal in the download folder and type:

```
gh attestation verify Starwright.zip --repo asterhall-nms/starwright
```

If the file is the original one, the command shows `Verification succeeded!`. It also works with `Starwright.exe`.

## License

Free to use, study, change and share for any noncommercial purpose, under the [PolyForm Noncommercial 1.0.0](LICENSE) license. Selling Starwright, or a program made from it, is not allowed. Versions 1.x keep their own license, the AGPL 3.

This license does not cover what belongs to others: the content of No Man's Sky, and the items listed in [LICENCES-TIERS.md](LICENCES-TIERS.md).

## Thanks

Starwright's first engine was [NMSE](https://github.com/vectorcmdr/NMSE), the work of vectorcmdr. The libraries and fonts used are listed in [LICENCES-TIERS.md](LICENCES-TIERS.md).

Unofficial project. No Man's Sky, its icons and models belong to Hello Games, which is not affiliated with this project.

For the code (in French): [the engine](docs/MOTEUR.md), [the app](application/README.md).
