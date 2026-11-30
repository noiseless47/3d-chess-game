# Technical Architecture and Implementation Walkthrough

This document explains how the chess game is put together: the Unity application, its chess rules model, the 3D board and interface, the local player/AI system, and the optional Python multiplayer server. It is based on the code currently in this repository. Paths below are relative to the repository root.

## 1. At a glance

The repository contains two cooperating applications:

1. **Unity game client** (`Assets/`): renders the 3D game, handles input and menus, maintains a local chess model for play, and optionally communicates with an online server.
2. **Python multiplayer service** (`ChessServer/`): hosts online game sessions, validates online moves, tracks authoritative game state and clocks, and exposes that state through a Flask HTTP API.

For local games the Unity chess model is authoritative. For online games the server is authoritative: it validates submitted moves and returns its current position and move history to both clients. The Unity client then applies received moves to its own model so it can animate and display them.

```text
Local play
Mouse / UI -> BoardManager -> ChessModel -> BoardManager -> 3D pieces + HUD
                                  ^
                         local Player / AI

Online play
Player input -> BoardManager -> NetworkMultiplayerManager / ChessNetworkClient
                                      | HTTP JSON
                                      v
                            Flask app -> GameSession
                                      | python-chess
                                      v
                         authoritative position / clocks
                                      |
                         HTTP polling to Unity clients
```

## 2. Repository map

| Path | Responsibility |
| --- | --- |
| `Assets/Scenes/Chess.unity` | Main Unity scene and its configured scene objects/components. |
| `Assets/Scripts/ChessModel/` | Board state, pieces, move objects, legal move generation, and chess end conditions. |
| `Assets/Scripts/ChessBoard/BoardManager.cs` | Main Unity match controller; routes input and player turns into the model and updates visual/UI state. |
| `Assets/Scripts/ChessBoard/` | Tile/board presentation, HUD/clocks, pooled objects, and visual materials. |
| `Assets/Scripts/ChessBoard/Pieces/` | Piece interaction and movement/capture presentation. |
| `Assets/Scripts/Player/` | Player abstraction plus random and minimax AI implementations. |
| `Assets/Scripts/Menu/` | Main menu, online lobby, pawn promotion, and result screens. |
| `Assets/Scripts/ChessNetworkClient.cs` | HTTP/JSON transport between Unity and the server. |
| `Assets/Scripts/NetworkMultiplayerManager.cs` | Connects lobby/network state to the Unity board and local player color. |
| `Assets/GPVFX_Prefabs/`, `Assets/GPVFX_3D Chess Set/` | 3D chess piece, tile, board, material, and model assets. |
| `Assets/Ressources/` | Sound and image assets (the spelling is part of the existing folder name). |
| `ChessServer/app.py` | Flask routes, request parsing, and HTTP response codes. |
| `ChessServer/game_session.py` | Per-game state, move/clock logic, and in-memory session manager. |
| `ChessServer/requirements.txt` | Python package dependencies, including Flask and `python-chess`. |

`Library/`, `Logs/`, and `UserSettings/` are Unity-generated/editor state rather than the core source architecture. The project uses the Unity version recorded in `ProjectSettings/ProjectVersion.txt`.

## 3. Unity runtime architecture

### 3.1 Scene and composition

Unity composes runtime behavior from `GameObject`s, components, serialized Inspector references, prefabs, and the active scene. The main scene is `Assets/Scenes/Chess.unity`; the Unity build settings point at that scene. `BoardManager` is the central match component. At startup it finds its child `TileManager`, `PieceManager`, and `ObjectPool`, constructs a new `ChessModel.ChessBoard`, initializes the HUD, wires events, and creates a visual GameObject for each occupied model square.

The model and visuals are deliberately separate. A `Piece` in the model stores chess identity and board position; the matching Unity `GameObject` provides mesh, material, animation, collider, and effects. `BoardManager` keeps a dictionary from model `Piece` references to their visual objects, so a model move can be reflected in the scene.

### 3.2 Main match controller: `BoardManager`

`Assets/Scripts/ChessBoard/BoardManager.cs` coordinates a match rather than defining chess rules itself. It:

- creates and resets the chess model;
- tracks which `Player` controls each color;
- receives tile clicks and asks the model for legal destinations;
- applies an accepted move to the model, then requests its visual movement/capture;
- handles castling animation events and promotion UI;
- advances turns, enables human input, and ticks the HUD clocks;
- handles local and online end-of-game display;
- exposes events for local moves and clock expiry so the network manager can react.

Human interaction is a two-stage click. The first click selects a current-side piece that has legal moves. The second click chooses one of its legal destinations; an invalid destination is treated as a possible new selection. The tile manager receives the legal move list to display highlights. `BoardManager` gates human interaction with `_humainPlayer`, `playing`, and online color/turn state.

For computer turns, `BoardManager.NextTurn()` calls the current `Player.GetDesiredMove()`. It then follows the same model-first, visual-second path as human play. In online mode, only the local color accepts human input; a remote move is applied through `ApplyRemoteMove()` after it has arrived from the server.

### 3.3 Chess rules model

The rules implementation is under `Assets/Scripts/ChessModel/` and does not depend on a rendered board for its position representation.

- **`ChessBoard`** owns a 64-element `Piece[]`, side to move, move history, castling rights, half-move counter, and position history.
- **`Piece`** stores color, type, square index, and material value. It generates attacks and pseudo-legal/legal moves for its piece type.
- **`Move`** describes source and destination indices, the moving piece, and any captured piece.
- **`MoveInfo`** stores prior state needed to reverse a move, including castling flags and prior piece type/counter state.

Square indices use `rank * 8 + file`, where file is 0 through 7 and rank is 0 through 7. The initial white back rank is indices 0–7 and white pawns 8–15; black pawns are 48–55 and the black back rank 56–63. This index convention maps to algebraic notation in the network adapter (`a1` index 0, `h8` index 63).

Move generation separates **pseudo-legal** moves (piece geometry and occupancy) from **legal** moves. To filter a move, the model temporarily plays it in simulation mode, checks whether its own king would remain in check, and undoes it. This play/unplay approach also supports the search AI. The history stack restores captured pieces, piece types, castling rights, side to move, and half-move state.

The model includes standard move/end-state details such as castling, promotion, check/checkmate, stalemate, dead positions, threefold repetition claims, and the 50-move claim. The HUD-facing board manager handles the actual promotion choice; promotion pauses normal turn advancement until completed. See `ChessBoard.InitializeBoard`, `Play`, `Unplay`, `GetAllLegalMoves`, `IsCheck`, and `EvaluateGameEnd` for the lifecycle.

### 3.4 Local player and AI layer

`Assets/Scripts/Player/Player.cs` defines the common player contract. The concrete players are:

- **Human:** represented by a null player entry for a color; the board manager enables clicks for that side.
- **`RandomPlayer`:** chooses among available legal moves randomly.
- **`MinmaxPlayer`:** explores candidate move sequences to a configured depth using minimax with alpha-beta pruning.

The minimax evaluator scores material (pawn 1, knight/bishop 3, rook 5, queen 9) and a small number of positional/castling terms in `ChessBoard.GetEvaluationScore()`. It maximizes for White and minimizes for Black. Simulated moves are undone after each branch. Move order is randomized, which can vary choices between equivalent searches. If search fails or finds no move unexpectedly, the implementation falls back to a random legal move when one exists. Greater search depth generally grows the search cost quickly because each candidate leads to further legal-move generation.

### 3.5 Board rendering, animation, and effects

`TileManager` maps model square indices to world coordinates and highlights legal targets. `ObjectPool` supplies piece objects from configured prefabs rather than repeatedly instantiating visual assets. `PieceManager` coordinates piece movement and captures; `PiecePieces` provides movement/arrival behavior for animated pieces where present. Capture presentation can trigger effects, and `GameHUD` maintains captured-piece displays. Castling is represented in the model as a king move plus a rook relocation event so the visual rook can move too.

The model is updated synchronously when a move is accepted; the animation is presentation that catches up to the resulting position. Promotion replaces the displayed pawn object with the selected piece visual while updating the same model `Piece` object's type.

### 3.6 HUD, menus, and camera

`GameHUD` presents turn/check information, captured pieces, clocks, and match controls. It can run local clocks and switch to server-supplied clock values for online games. `PromotionUIScript` collects the human promotion choice. `EndGameUI` presents results. `MainMenuScpirt` (existing spelling) and `MultiplayerMenuUI` handle mode selection and online lobby operations. `CameraController` and the board manager's camera references control viewing/orientation; Space and the HUD board-view setting can switch the view.

Menu selection creates a mapping of White/Black to human or AI `Player` objects and passes it to `BoardManager.InitialisePlay`. This is how the same board and rules model support local player-vs-player, player-vs-AI, and AI-vs-AI modes.

## 4. Local move lifecycle

For a local human move, the path is:

1. A click reaches a tile interaction component and calls `BoardManager.ClickTile(squareIndex)`.
2. On selection, `ChessBoard.GetMoveFromPosition()` returns legal moves for the current side; the tile layer displays their destinations.
3. On a legal destination, the board manager registers a capture for the HUD, calls `ChessBoard.Play(move)`, and requests the matching visual movement/capture.
4. The model changes side to move and evaluates checkmate/draw conditions. The board manager emits a local-move event for subscribers.
5. If it is a promotion, turn progression waits for the promotion UI/AI choice; otherwise the board manager advances to the next player after its update step.
6. The HUD clock ticks for the side to move and the result UI appears when the game finishes.

The AI path enters at step 2 differently: the active `Player` computes a move from the same `ChessBoard`, then the board manager applies and displays it using the same downstream path.

## 5. Online architecture

### 5.1 Unity network components

`ChessNetworkClient` is the low-level transport component. It uses Unity coroutines and `UnityWebRequest` to send JSON requests, parse JSON response classes such as `GameStateData`, and raise state/error events. It generates a per-client GUID-like player identifier in `Awake`. The server URL is serialized and defaults to `http://localhost:5000`.

`NetworkMultiplayerManager` coordinates game creation/joining, stores the game ID and local color, subscribes to network state, translates algebraic squares to model indices, and hands server moves/results/clocks to `BoardManager`. `BoardManager` emits the local move event for networking; remote moves are applied via `ApplyRemoteMove` after the server reports them.

The transport polls `GET /game/{id}/state` every 0.5 seconds while joined. A successful local move POST also returns a state immediately. This is ordinary HTTP request/response synchronization, not a persistent socket connection. Consequently an opponent's move may be displayed after the next poll interval plus network and frame delay.

### 5.2 Flask server and session model

`ChessServer/app.py` builds the Flask app, enables CORS for browser-like cross-origin clients, validates request shapes, maps routes to session operations, and returns JSON plus HTTP statuses. `create_app(session_manager=None)` supports injecting a manager, which is useful for isolated API tests.

`ChessServer/game_session.py` contains:

- **`GameSession`**: one game's board, player IDs, chronological move list, result state, draw offer, and clocks.
- **`GameSessionManager`**: a lock-protected mapping of game IDs to sessions; creates, looks up, lists, and deletes them.

The server uses `python-chess` for standard chess legality, FEN serialization, SAN move labels, checkmate and automatic draw/outcome detection, and draw-claim checks. A session becomes active when both color slots are occupied. Each session uses an `RLock` so state changes and reads within a session are serialized; the manager has its own lock around the session mapping.

Game sessions live only in process memory. Restarting the Python server loses the games. Player IDs distinguish the two participants for turn checks and reconnects, but are not authenticated credentials.

### 5.3 HTTP API and state exchange

The current API routes are implemented in `ChessServer/app.py`:

| Method and route | Purpose |
| --- | --- |
| `GET /health` | Health check. |
| `POST /game/create` | Create a game; accepts optional `clock_seconds` and `increment_seconds`. |
| `POST /game/<id>/join` | Claim White or Black with a `player_id`. |
| `GET /game/<id>/state` | Read FEN, move list, turn, status, draw information, and clocks. |
| `POST /game/<id>/move` | Validate and apply a move (`from`, `to`, optional `promotion`). |
| `POST /game/<id>/claim-draw` | Claim threefold repetition or the 50-move rule when valid. |
| `POST /game/<id>/draw-offer` | Offer a draw after a move or accept the other player's pending offer. |
| `POST /game/<id>/end` | Request an allowed result such as resignation; server controls timeout/checkmate. |
| `DELETE /game/<id>/delete` | Remove a session. |
| `GET /games` | List session states. |

A typical online match proceeds as follows:

1. Host posts create and receives a short game ID.
2. Each client joins the chosen color with its player ID. The session starts once both seats are filled.
3. A player submits an algebraic source/destination. The server checks session status, settles possible timeout, verifies whose turn it is, parses squares/promotion, and tests the candidate against legal moves.
4. If valid, the server updates its `python-chess` board, appends move metadata, updates clocks/turn, and detects automatic game endings.
5. The submitting client receives the updated state; the other client sees that state on its next polling request. Both clients update their local presentation/model from the ordered move list.

The server response includes FEN (`board_state`), `current_turn`, `game_status`, `winner`, `reason`, `move_count`, the move list, and white/black clock seconds. Move entries include the player/color, algebraic `from`/`to`, promotion, move number, and server-side SAN.

### 5.4 Online clocks and validation boundary

Each online game has a base clock and optional increment. The server measures elapsed time using a monotonic clock and stores remaining time at turn boundaries. State requests and move attempts settle flag fall, so the clock continues to progress even though it is represented by server-side calculations rather than a background timer thread. The create endpoint currently accepts a 60-second to 24-hour base clock and 0 to 3600 seconds increment; values are sent as seconds.

The local Unity model also generates legal moves to guide interaction, but the server repeats legality and turn checks. This matters because client-side UI checks alone are not authoritative: a modified client could send arbitrary requests. The online server is the final decision point for moves and timeouts. The current service does not provide account authentication, durable storage, or encrypted transport by default; the IDs are identifiers rather than proof of identity.

## 6. Data conversion across layers

The Unity model uses numeric indices 0–63. The online API uses human-readable algebraic squares (`a1` through `h8`) and JSON. `NetworkMultiplayerManager` performs conversions in both directions. The server's `python-chess` library also represents squares internally as indices, but serializes the complete board as FEN and moves as algebraic source/destination strings.

The main representation boundary is:

```text
Unity Move { StartPosition, EndPosition, Piece, captured piece }
              <-> algebraic { from: "e2", to: "e4", promotion: "q" }
              -> server python-chess board + chronological move record
              <- FEN + moves + clocks + turn/result state
```

Unity's JSON data classes are in `ChessNetworkClient.cs`. They are simple serializable DTOs (data transfer objects), not the rules engine. The server's API response contracts and examples are also documented in `ChessServer/API_RESPONSES.md`.

## 7. Configuration and running

### Unity

Open the repository using the editor version in `ProjectSettings/ProjectVersion.txt`, let Unity import assets, open `Assets/Scenes/Chess.unity`, and run the scene. The main menu selects local modes or opens online multiplayer. Online setup needs a reachable server URL configured on the `ChessNetworkClient` component; `localhost` only works when the client and server run on the same machine.

### Python server

From `ChessServer/`, install packages from `requirements.txt` and run `python app.py`. The server binds to `0.0.0.0`; port defaults to 5000 and can be changed with the `PORT` environment variable. `GET /health` is a simple liveness check. Detailed setup and endpoint examples are in `ChessServer/README.md` and `ChessServer/API_RESPONSES.md`.

## 8. Design characteristics and practical limits

- **Layer separation:** rules state is distinct from Unity rendering, which makes legal move generation usable by UI and AI without inspecting meshes.
- **Single-process multiplayer:** the server can manage multiple games, but sessions are in-memory and disappear on restart.
- **Polling synchronization:** clients make repeated state reads every 500 ms; this is straightforward but adds latency and request overhead compared with server push/WebSockets.
- **No player account system:** player IDs are generated identifiers and are not authentication.
- **Duplicate local/server rule engines:** local games use the C# rules implementation; online games use `python-chess` on the server. Online moves cross that boundary as squares/promotion and returned state/history.
- **AI search cost:** minimax with alpha-beta pruning searches to a configured depth; cost still increases rapidly with branching factor and depth.
- **Scene wiring matters:** Unity object references, prefabs, serialized fields, and component placement are part of runtime composition; missing Inspector assignments can affect presentation even when the rules model is correct.

## 9. Suggested reading order in the source

To trace a move end to end, read these files in order:

1. `Assets/Scripts/ChessBoard/BoardManager.cs` — input, turn progression, and model/presentation coordination.
2. `Assets/Scripts/ChessModel/ChessBoard.cs` and `Piece.cs` — board state and legality.
3. `Assets/Scripts/ChessBoard/GameHUD.cs` and `Pieces/PieceManager.cs` — clocks/HUD and visual move effects.
4. `Assets/Scripts/Player/MinimaxPlayer.cs` — AI move selection.
5. `Assets/Scripts/NetworkMultiplayerManager.cs` and `Assets/Scripts/ChessNetworkClient.cs` — client synchronization.
6. `ChessServer/app.py` and `ChessServer/game_session.py` — HTTP API and authoritative online rules/state.
