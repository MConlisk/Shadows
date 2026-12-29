# Playing together

There is no central server and there are no accounts. Somebody hosts a world, and others join it. A host is either your
own game while you play, or a small program called `Shadows.Server` left running somewhere.

Everyone needs the same version of the game. If two don't match, the one who can't get in is told which side is older.

## On your own computer

1. Start the game and choose **Play, and let others join you**.
2. Choose a password if you want one. Without one, anybody who can reach your computer can walk in.
3. Press Esc once you are in. **This world**, in the menu, shows the address to give people, such as `192.168.1.5`.
4. They choose **Join someone** and type it in.

The world is there for as long as you are playing. It is the same world as when you play alone. You have one normal world and
one hardcore one, and **Your world** on the title screen chooses between them.

**People in the same house** can join straight away. If they can't, your computer's firewall is probably asking for
permission: let Shadows through.

**People anywhere else** can't reach your computer until your router lets them. Either:

- open your router's settings and forward **TCP port 7432** to your computer, then give people your public address (search
  for "what is my IP"); or
- put everyone on the same private network with a tool such as Tailscale or ZeroTier, and give them your address on that.
  Nothing has to be opened to the internet, so this is the safer of the two.

Some internet providers share one address among many homes. Then forwarding can't work, and the second way or a rented
server will.

## On a server online

Any small Linux or Windows machine will do. It needs no screen or graphics card, and about 200 MB of memory for 16 players.

1. On your own computer, build the program for the machine it will run on. What comes out needs nothing else installed.

   ```
   dotnet publish src/Shadows.Server -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o server
   ```

   For a Windows machine use `win-x64`, and for an ARM one `linux-arm64`.

2. Copy `server/Shadows.Server` to the machine and start it:

   ```
   ./Shadows.Server --world world.sav --password "something long"
   ```

3. Let TCP port 7432 through the machine's firewall, and through the hosting company's if it has one of its own.
4. People choose **Join someone** and type the machine's address.

| Option | |
|---|---|
| `--world <file>` | the world to keep, `world.sav` unless you say otherwise |
| `--mode <mode>` | what a **new** world is: `normal`, unless you say `hardcore`. A world stays what it was made |
| `--seed <number>` | what a **new** world is made from. The same number makes the same land. Any number at all, unless you give one |
| `--port <number>` | where people join, 7432 unless you say otherwise. If you change it, people type `address:port` |
| `--password <words>` | what people must know. Setting `SHADOWS_PASSWORD` instead keeps it out of the machine's list of running programs |
| `--players <number>` | how many may be there at once, 16 unless you say otherwise |

In a **normal** world people keep what they carry when they fall, and nobody can break anything on someone else's land. In a
**hardcore** one they drop it all where they fell, and strongholds can be broken into. To host both, run two servers with a
world file and a port each.

While it runs you can type `players`, `say <words>`, `kick <name>`, `save` and `stop`. It saves every 30 seconds, and
whenever it is stopped.

A world never ends. Whenever the darkness is beaten, or has the town, it draws back and begins again, and the server says so. It only
spreads while somebody is playing, so an empty server loses nothing. For another world, stop the server and give `--world` a new file.

To have a Linux machine keep it running, and start it again after a restart, make `/etc/systemd/system/shadows.service`:

```
[Unit]
Description=Shadows
After=network-online.target

[Service]
User=shadows
WorkingDirectory=/home/shadows
Environment="SHADOWS_PASSWORD=something long"
ExecStart=/home/shadows/Shadows.Server --world world.sav
Restart=on-failure

[Install]
WantedBy=multi-user.target
```

then `systemctl enable --now shadows`.

## Moving a world

A world is one file. Yours are `world.sav`, which is normal, and `hardcore.sav`, in the game's own folder:

| | |
|---|---|
| Windows | `%LOCALAPPDATA%\Shadows` |
| Linux | `~/.local/share/Shadows` |
| Mac | `~/Library/Application Support/Shadows` |

Stop the game or server first, then copy the file to where it is going. Everyone who has played in it keeps their land,
belongings and quests, you included. A world's mode is kept in the file, so it doesn't matter what it is called.

## Who is who

- You are a key, not a name. The game makes one the first time it runs and keeps it as `me.key` in the folder above. That
  is how a host knows you, so nobody can take your land by typing your name. **Whoever has that file is you.** Keep a
  copy, and don't share it.
- Two people can't use the same name in one world. You can change yours, and keep everything.
- The game remembers each host it has met. If a different computer ever answers at the same address, it refuses to join
  and says so. If the host really has moved or been set up again, delete its line from `known-hosts.txt` in the folder above.
  A server's own key is the `.key` file beside its world. Copy it along with the world and nobody will notice the move.
- Everything between you and a host is encrypted.
