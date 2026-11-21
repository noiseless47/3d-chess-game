"""Thread-safe in-memory chess sessions backed by python-chess."""

from threading import RLock
from typing import Dict, List, Optional
import time
import uuid

import chess


class GameSession:
    """One chess game, with all moves validated against its authoritative board."""

    DEFAULT_CLOCK_SECONDS = 10 * 60

    def __init__(self, game_id: str, clock_seconds: float = DEFAULT_CLOCK_SECONDS,
                 increment_seconds: float = 0):
        self.game_id = game_id
        self.white_player_id: Optional[str] = None
        self.black_player_id: Optional[str] = None
        self.board = chess.Board(self._init_board_fen())
        self.moves: List[Dict] = []
        self.game_status = "waiting"
        self.winner: Optional[str] = None
        self.reason: Optional[str] = None
        self.draw_offer_by: Optional[str] = None
        self.clock_seconds = float(clock_seconds)
        self.increment_seconds = float(increment_seconds)
        self.remaining_seconds = {"white": self.clock_seconds, "black": self.clock_seconds}
        self.turn_started_at: Optional[float] = None
        self.lock = RLock()

    @property
    def current_turn(self) -> str:
        return "white" if self.board.turn == chess.WHITE else "black"

    @current_turn.setter
    def current_turn(self, color: str) -> None:
        if color not in ("white", "black"):
            raise ValueError("current_turn must be 'white' or 'black'")
        self.board.turn = chess.WHITE if color == "white" else chess.BLACK

    @property
    def board_state(self) -> str:
        return self.board.fen()

    @board_state.setter
    def board_state(self, fen: str) -> None:
        self.board = chess.Board(fen)

    @staticmethod
    def _init_board_fen() -> str:
        """Keep the original helper while using python-chess for board setup."""
        return chess.STARTING_FEN

    def add_player(self, player_id: str, color: str) -> bool:
        with self.lock:
            if color not in ("white", "black"):
                return False
            if self.game_status != "waiting" and self.game_status != "active":
                return False
            current = self.white_player_id if color == "white" else self.black_player_id
            other = self.black_player_id if color == "white" else self.white_player_id
            if current == player_id:
                return True  # allow a reconnect by the same player
            if current is not None or other == player_id:
                return False
            if color == "white":
                self.white_player_id = player_id
            else:
                self.black_player_id = player_id
            if self.white_player_id is not None and self.black_player_id is not None:
                self.game_status = "active"
                self.turn_started_at = time.monotonic()
            return True

    def is_ready(self) -> bool:
        """Compatibility helper: both color slots are occupied."""
        with self.lock:
            return self.white_player_id is not None and self.black_player_id is not None

    def try_add_move(self, player_id: str, move_data: Dict) -> Optional[str]:
        """Apply a legal move. Return an explanatory error, or None on success."""
        with self.lock:
            if self.game_status != "active":
                return "Game is not active"
            now = time.monotonic()
            self._settle_timeout(now)
            if self.game_status != "active":
                return "Time expired"
            color = self.current_turn
            expected_player = self.white_player_id if color == "white" else self.black_player_id
            if player_id != expected_player:
                return "Not your turn"

            source = move_data.get("from")
            destination = move_data.get("to")
            if not isinstance(source, str) or not isinstance(destination, str):
                return "from and to must be algebraic squares such as e2 and e4"
            try:
                from_square = chess.parse_square(source.lower())
                to_square = chess.parse_square(destination.lower())
            except ValueError:
                return "Invalid square; use algebraic notation from a1 to h8"

            promotion = move_data.get("promotion")
            if promotion is not None:
                if not isinstance(promotion, str) or promotion.lower() not in ("q", "r", "b", "n"):
                    return "promotion must be q, r, b, or n"
                promotion_piece = {"q": chess.QUEEN, "r": chess.ROOK,
                                   "b": chess.BISHOP, "n": chess.KNIGHT}[promotion.lower()]
            else:
                promotion_piece = None

            candidate = chess.Move(from_square, to_square, promotion=promotion_piece)
            if self.board.piece_type_at(from_square) == chess.PAWN and chess.square_rank(to_square) in (0, 7):
                # Keep older clients compatible when they omit their promotion choice.
                if promotion_piece is None:
                    candidate = chess.Move(from_square, to_square, promotion=chess.QUEEN)
            elif promotion_piece is not None:
                return "Promotion is only valid when a pawn reaches the last rank"

            if candidate not in self.board.legal_moves:
                return "Illegal move"

            self.remaining_seconds[color] = self._remaining_for(color, now)
            san = self.board.san(candidate)
            self.board.push(candidate)
            self.moves.append({
                "player_id": player_id,
                "color": color,
                "from": source.lower(),
                "to": destination.lower(),
                "promotion": chess.piece_symbol(candidate.promotion) if candidate.promotion else None,
                "move_number": len(self.moves) + 1,
                "san": san,
            })
            # Moving after an offer declines it under the Laws of Chess.
            self.draw_offer_by = None
            self._finish_if_over()
            if self.game_status == "active":
                self.remaining_seconds[color] += self.increment_seconds
                self.turn_started_at = now
            return None

    def add_move(self, player_id: str, move_data: Dict) -> bool:
        """Backward-compatible boolean move API; detailed callers use try_add_move."""
        return self.try_add_move(player_id, move_data) is None

    def _finish_if_over(self) -> None:
        # Threefold repetition and the 50-move rule require a player claim in
        # the supplied Laws; only automatic endings are settled here.
        outcome = self.board.outcome(claim_draw=False)
        if outcome is None:
            return
        self.game_status = "finished"
        self.winner = ("white" if outcome.winner == chess.WHITE else
                       "black" if outcome.winner == chess.BLACK else "draw")
        termination = outcome.termination.name.lower()
        self.reason = "checkmate" if termination == "checkmate" else termination
        self.turn_started_at = None

    def _remaining_for(self, color: str, now: float) -> float:
        remaining = self.remaining_seconds[color]
        if self.game_status == "active" and color == self.current_turn and self.turn_started_at is not None:
            remaining -= max(0.0, now - self.turn_started_at)
        return max(0.0, remaining)

    def _settle_timeout(self, now: Optional[float] = None) -> None:
        if self.game_status != "active" or self.turn_started_at is None:
            return
        now = time.monotonic() if now is None else now
        loser = self.current_turn
        remaining = self._remaining_for(loser, now)
        if remaining > 0:
            return
        self.remaining_seconds[loser] = 0.0
        winner = "black" if loser == "white" else "white"
        winner_color = chess.BLACK if winner == "black" else chess.WHITE
        if self.board.has_insufficient_material(winner_color):
            winner = "draw"
        self.game_status, self.winner, self.reason = "finished", winner, "timeout"
        self.turn_started_at = None

    def end_game(self, winner: str, reason: str, player_id: Optional[str] = None) -> Optional[str]:
        """Record a resignation, agreed draw, or timeout.

        `player_id` is optional to preserve the original API contract. It is only
        an identifier, not authentication; public deployments need real credentials.
        Checkmate and board-based draws are determined from the chess position.
        """
        with self.lock:
            if reason == "timeout":
                self._settle_timeout()
            if self.game_status == "finished":
                if self.winner == winner and self.reason == reason:
                    return None
                if self.winner == "draw" and winner == "draw" and reason in ("draw", "agreement"):
                    return None
                return "Game is already finished"
            if self.game_status != "active":
                return "Game is not active"
            if player_id is not None and player_id not in (self.white_player_id, self.black_player_id):
                return "Player is not part of this game"
            if reason == "resignation":
                if winner not in ("white", "black"):
                    return "A resignation winner must be white or black"
                if player_id is not None:
                    player_color = "white" if player_id == self.white_player_id else "black"
                    expected_winner = "black" if player_color == "white" else "white"
                    if winner != expected_winner:
                        return "A resignation winner must be the other player"
            elif reason in ("draw", "agreement"):
                return "A draw by agreement requires an offer and acceptance"
            elif reason == "timeout":
                return "Timeout results are determined by the server clock"
            elif reason == "checkmate":
                return "Checkmate is determined automatically from legal moves"
            else:
                return "Reason must be resignation, draw, or timeout"
            self.game_status, self.winner, self.reason = "finished", winner, reason
            self.turn_started_at = None
            return None

    def claim_draw(self, player_id: str) -> Optional[str]:
        """Claim a threefold repetition or 50-move draw on the player's turn."""
        with self.lock:
            if self.game_status != "active":
                return "Game is not active"
            now = time.monotonic()
            self._settle_timeout(now)
            if self.game_status != "active":
                return "Time expired"
            color = self.current_turn
            expected = self.white_player_id if color == "white" else self.black_player_id
            if player_id != expected:
                return "Not your turn"
            if not (self.board.can_claim_threefold_repetition() or self.board.can_claim_fifty_moves()):
                opponent = "black" if color == "white" else "white"
                self.remaining_seconds[opponent] += 180.0
                return "Draw claim is not valid; three minutes were added to the opponent's clock"
            self.game_status, self.winner, self.reason = "finished", "draw", "draw_claim"
            self.turn_started_at = None
            self.draw_offer_by = None
            return None

    def offer_draw(self, player_id: str, accept: bool = False) -> Optional[str]:
        """Offer a draw after a move, or accept the opponent's outstanding offer."""
        with self.lock:
            if self.game_status != "active":
                return "Game is not active"
            now = time.monotonic()
            self._settle_timeout(now)
            if self.game_status != "active":
                return "Time expired"
            if player_id not in (self.white_player_id, self.black_player_id):
                return "Player is not part of this game"
            if accept:
                if self.draw_offer_by is None:
                    return "There is no draw offer to accept"
                if self.draw_offer_by == player_id:
                    return "You cannot accept your own draw offer"
                self.game_status, self.winner, self.reason = "finished", "draw", "draw_agreement"
                self.turn_started_at = None
                self.draw_offer_by = None
                return None

            offerer_color = "white" if player_id == self.white_player_id else "black"
            if not self.moves:
                return "A draw can only be offered after making a move"
            if offerer_color == self.current_turn:
                return "Offer a draw immediately after making your move"
            if self.draw_offer_by is not None:
                return "A draw offer is already pending"
            self.draw_offer_by = player_id
            return None

    def get_game_state(self) -> Dict:
        with self.lock:
            now = time.monotonic()
            self._settle_timeout(now)
            return {
                "game_id": self.game_id,
                "white_player_id": self.white_player_id,
                "black_player_id": self.black_player_id,
                "board_state": self.board.fen(),
                "moves": list(self.moves),
                "current_turn": self.current_turn,
                "game_status": self.game_status,
                "winner": self.winner,
                "reason": self.reason,
                "draw_offer_by": self.draw_offer_by,
                "can_claim_draw": self.board.can_claim_threefold_repetition() or self.board.can_claim_fifty_moves(),
                "move_count": len(self.moves),
                "white_time_seconds": self._remaining_for("white", now),
                "black_time_seconds": self._remaining_for("black", now),
                "clock_seconds": self.clock_seconds,
                "increment_seconds": self.increment_seconds,
            }


class GameSessionManager:
    """Manages in-memory games. Games disappear when the server restarts."""

    def __init__(self, clock_seconds: float = GameSession.DEFAULT_CLOCK_SECONDS,
                 increment_seconds: float = 0):
        self.sessions: Dict[str, GameSession] = {}
        self.lock = RLock()
        self.clock_seconds = clock_seconds
        self.increment_seconds = increment_seconds

    def create_game(self, clock_seconds: Optional[float] = None,
                    increment_seconds: Optional[float] = None) -> str:
        with self.lock:
            game_id = uuid.uuid4().hex[:8]
            while game_id in self.sessions:
                game_id = uuid.uuid4().hex[:8]
            self.sessions[game_id] = GameSession(
                game_id,
                self.clock_seconds if clock_seconds is None else clock_seconds,
                self.increment_seconds if increment_seconds is None else increment_seconds,
            )
            return game_id

    def get_session(self, game_id: str) -> Optional[GameSession]:
        with self.lock:
            return self.sessions.get(game_id)

    def delete_session(self, game_id: str) -> bool:
        with self.lock:
            return self.sessions.pop(game_id, None) is not None

    def list_active_games(self) -> List[Dict]:
        with self.lock:
            sessions = list(self.sessions.values())
        return [session.get_game_state() for session in sessions]
