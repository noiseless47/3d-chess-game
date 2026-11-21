# 3D Chess

A cartoon-styled 3D chess game with animated pieces, sound effects, and explosions. The project was created in October 2021 in collaboration with [Julien Withfield](https://github.com/thekidvoomer) for CS412/512 - Computer Games Design at Bishop's University. The original project report and requirements are in the `DOCUMENTATION_*.md` files.

The project is currently configured for **Unity 6.2** (`6000.2.12f1`). The original game was developed with Unity 2021.3.8f1 LTS and Rider 2021.

## Game modes and features

- Play against the AI as White or Black. The AI uses minimax with alpha-beta pruning, with Easy, Medium, and Hard depth settings.
- Play locally against another person, or watch AI vs. AI.
- Play online against another person through the optional Flask server.
- The match HUD shows each side's clock, move number, check status, and material balance. Games start with 10 minutes per side; online clocks are enforced by the server.
- The board logic includes castling, pawn promotion, and en passant. The online server now validates legal moves independently.
- Explore the cartoon visuals, piece animations, sound effects, and board effects.

### Main menu

![Main menu](https://user-images.githubusercontent.com/71391756/185758491-5501a635-2e37-4974-b6ab-fde13b5629ad.png)

### Mode selection

![Mode selection](https://user-images.githubusercontent.com/71391756/185759198-9cc48579-9790-400f-9694-133d09e17e61.png)

## Run the Unity game

Open this folder in Unity Hub using the configured editor version, then open `Assets/Scenes/Chess.unity` and run it. The downloadable build referenced by the original project documentation is not included in this repository.

## Run online multiplayer locally

See [ChessServer/README.md](ChessServer/README.md) for Python setup and server instructions. Start the server on port `5000`; the Unity `ChessNetworkClient` default URL is `http://localhost:5000`. For two computers, set the Unity client's **Server URL** to the server computer's reachable LAN address.

The server uses `python-chess` to validate legal moves and maintain authoritative game state. It is a development prototype: sessions are in memory and player IDs are not authenticated credentials. Do not expose it to the public internet as a trusted service.

## Project contents

- `Assets/Scripts/ChessModel` — chess board, pieces, and move logic.
- `Assets/Scripts/Player` — human, random, and minimax players.
- `Assets/Scripts/ChessBoard` — Unity board and piece presentation.
- `Assets/Scripts/ChessNetworkClient.cs` — Unity REST client.
- `ChessServer` — Flask API, authoritative online game sessions, and server tests.
- `DOCUMENTATION_*.md` — original course project report and requirements.
