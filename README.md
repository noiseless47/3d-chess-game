# 3D Chess

A 3D chess game built with Unity. Play against another person on one computer, play against the AI, watch two AI players, or play online through the included Python server.

The project began as a course project at Bishops University in 2021, created with [Julien Withfield](https://github.com/thekidvoomer). The original report and requirements are in the `DOCUMENTATION_*.md` files.

## Open and run the game

1. Install [Unity Hub](https://unity.com/download) and the Unity Editor version listed in [`ProjectSettings/ProjectVersion.txt`](ProjectSettings/ProjectVersion.txt) (`6000.6.3f1`).
2. In Unity Hub, choose **Add project from disk** and select this repository folder.
3. Open the project and wait for Unity to import its assets.
4. Open `Assets/Scenes/Chess.unity` and press **Play**.

`Assets/Scenes/Chess.unity` is also the scene enabled in the project's build settings. Unity may take a while to import the included art and environment assets the first time.

## Play

From the main menu, choose **Start**, then select a game mode:

- **Player vs Player** - two people take turns on the same computer.
- **Player vs AI** - choose your color and the AI difficulty.
- **AI vs AI** - watch two AI players compete.
- **Online Multiplayer** - host a game or join one using its game ID. The host chooses the clock before sharing the ID.

For local games, choose a time control before the match starts. The format is **minutes + seconds added after each move**; for example, `5 + 3` starts each player with five minutes and adds three seconds after each move.

### In-game controls

- Click one of your pieces, then click a highlighted destination square to move it.
- Press **Space** to flip the board view.
- Press **Escape** to pause or resume.
- Use the gear button for match settings, including master volume, board view, and returning to the main menu.

The match display shows both clocks, whose turn it is, check status, and captured pieces.

## Play online

Online play needs a running server. The Unity client is configured to use `http://localhost:5000` by default, which works when the server and game are on the same computer.

### Start the server

Install Python 3.9 or later, then open a terminal in `ChessServer` and run:

```powershell
py -3 -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install -r requirements.txt
python app.py
```

The server listens on port `5000`. Check that it is running by opening <http://localhost:5000/health>; a healthy server responds with `{"status":"healthy"}`.

### Connect two computers

1. Run the server on a computer both players can reach.
2. Find that computer's local network (LAN) IP address.
3. In the Unity Inspector, set the `ChessNetworkClient` **Server URL** to `http://<server-ip>:5000` on each game client. For example: `http://192.168.1.25:5000`.
4. In the game, one player hosts and shares the displayed game ID. The other player chooses **Join** and enters that ID.

Allow incoming connections to port `5000` in the server computer's firewall if the clients cannot connect. `localhost` only refers to the computer running the client, so it will not work for another computer.

The server validates moves and clocks and keeps active games in memory. Games are lost when the server stops. Player IDs are not authenticated accounts, so use this server on a trusted network rather than exposing it as a public service.

For API endpoints and request examples, see the [server guide](ChessServer/README.md) and [API response reference](ChessServer/API_RESPONSES.md).

## Project layout

| Path | Contents |
| --- | --- |
| `Assets/Scenes/Chess.unity` | Main Unity scene |
| `Assets/Scripts/ChessModel/` | Chess board, pieces, and move rules |
| `Assets/Scripts/Player/` | Human, random, and minimax players |
| `Assets/Scripts/ChessBoard/` | Board presentation, HUD, clocks, and piece interaction |
| `Assets/Scripts/Menu/` | Main menu, multiplayer menu, and end-game UI |
| `Assets/Scripts/ChessNetworkClient.cs` | Unity client for online games |
| `ChessServer/` | Flask server, game sessions, API guide, and server tests |
| `DOCUMENTATION_*.md` | Original course report and requirements |

## Credits

Created in October 2021 with [Julien Withfield](https://github.com/thekidvoomer) for CS412/512 - Computer Games Design at Bishops University. The project has since been updated to a newer Unity version; see `ProjectSettings/ProjectVersion.txt` for the version to use.
