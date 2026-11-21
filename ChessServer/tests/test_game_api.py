import time
import unittest

import chess

from app import create_app
from game_session import GameSession, GameSessionManager


class GameSessionTests(unittest.TestCase):
    def setUp(self):
        self.session = GameSession("test-game")
        self.session.add_player("white-player", "white")
        self.session.add_player("black-player", "black")

    def play(self, player_id, source, destination, promotion=None):
        return self.session.try_add_move(player_id, {
            "from": source, "to": destination, "promotion": promotion,
        })

    def test_legal_move_updates_fen_history_and_turn(self):
        self.assertIsNone(self.play("white-player", "e2", "e4"))
        state = self.session.get_game_state()
        self.assertEqual(state["current_turn"], "black")
        self.assertEqual(state["move_count"], 1)
        self.assertEqual(state["moves"][0]["san"], "e4")
        self.assertEqual(chess.Board(state["board_state"]).piece_at(chess.E4), chess.Piece(chess.PAWN, chess.WHITE))

    def test_legacy_helpers_keep_their_original_shapes(self):
        self.assertTrue(self.session.is_ready())
        self.assertTrue(self.session.add_move("white-player", {"from": "e2", "to": "e4"}))
        self.assertFalse(self.session.add_move("black-player", {"from": "e7", "to": "e4"}))

    def test_rejects_wrong_turn_and_illegal_moves_without_mutation(self):
        original_fen = self.session.board_state
        self.assertEqual(self.play("black-player", "e7", "e5"), "Not your turn")
        self.assertEqual(self.play("white-player", "e2", "e5"), "Illegal move")
        self.assertEqual(self.play("white-player", "z9", "e5"), "Invalid square; use algebraic notation from a1 to h8")
        self.assertEqual(self.session.board_state, original_fen)
        self.assertEqual(self.session.moves, [])

    def test_promotion_defaults_to_queen_and_accepts_underpromotion(self):
        self.session.board = chess.Board("4k3/P7/8/8/8/8/8/4K3 w - - 0 1")
        self.assertIsNone(self.play("white-player", "a7", "a8"))
        self.assertEqual(self.session.board.piece_at(chess.A8), chess.Piece(chess.QUEEN, chess.WHITE))
        self.assertEqual(self.session.moves[0]["promotion"], "q")

        self.session.board = chess.Board("4k3/P7/8/8/8/8/8/4K3 w - - 0 1")
        self.session.moves.clear()
        self.assertIsNone(self.play("white-player", "a7", "a8", "n"))
        self.assertEqual(self.session.board.piece_at(chess.A8), chess.Piece(chess.KNIGHT, chess.WHITE))
        self.assertEqual(self.session.moves[0]["promotion"], "n")

    def test_castling_and_en_passant_are_validated(self):
        self.session.board = chess.Board("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1")
        self.assertIsNone(self.play("white-player", "e1", "g1"))
        self.assertEqual(self.session.board.piece_at(chess.F1), chess.Piece(chess.ROOK, chess.WHITE))

        self.session.board = chess.Board("4k3/3p4/8/4P3/8/8/8/4K3 b - - 0 1")
        self.session.moves.clear()
        self.assertIsNone(self.play("black-player", "d7", "d5"))
        self.assertIsNone(self.play("white-player", "e5", "d6"))
        self.assertEqual(self.session.board.piece_at(chess.D6), chess.Piece(chess.PAWN, chess.WHITE))
        self.assertIsNone(self.session.board.piece_at(chess.D5))

    def test_checkmate_finishes_game_on_server(self):
        for player, source, destination in [
            ("white-player", "f2", "f3"),
            ("black-player", "e7", "e5"),
            ("white-player", "g2", "g4"),
            ("black-player", "d8", "h4"),
        ]:
            self.assertIsNone(self.play(player, source, destination))
        state = self.session.get_game_state()
        self.assertEqual(state["game_status"], "finished")
        self.assertEqual(state["winner"], "black")
        self.assertEqual(state["reason"], "checkmate")

    def test_draw_requires_claim_or_mutual_agreement(self):
        self.assertIsNone(self.play("white-player", "e2", "e4"))
        self.assertIsNone(self.session.offer_draw("white-player"))
        self.assertEqual(self.session.draw_offer_by, "white-player")
        self.assertIsNone(self.session.offer_draw("black-player", accept=True))
        self.assertEqual(self.session.winner, "draw")
        self.assertEqual(self.session.reason, "draw_agreement")

    def test_valid_and_invalid_draw_claims(self):
        self.session.board = chess.Board("4k3/8/8/8/8/8/8/4K3 w - - 100 51")
        black_time = self.session.remaining_seconds["black"]
        self.assertIsNone(self.session.claim_draw("white-player"))
        self.assertEqual(self.session.reason, "draw_claim")

        self.session = GameSession("invalid-claim")
        self.session.add_player("white-player", "white")
        self.session.add_player("black-player", "black")
        black_time = self.session.remaining_seconds["black"]
        self.assertIn("three minutes", self.session.claim_draw("white-player"))
        self.assertEqual(self.session.remaining_seconds["black"], black_time + 180)

    def test_draw_offer_is_only_allowed_after_a_move(self):
        self.assertIn("after making a move", self.session.offer_draw("white-player"))
        self.assertIsNone(self.play("white-player", "e2", "e4"))
        self.assertIsNone(self.session.offer_draw("white-player"))
        self.assertIsNone(self.play("black-player", "e7", "e5"))
        self.assertIsNone(self.session.draw_offer_by)


class GameApiTests(unittest.TestCase):
    def setUp(self):
        self.manager = GameSessionManager()
        self.app = create_app(self.manager)
        self.app.config["TESTING"] = True
        self.client = self.app.test_client()
        response = self.client.post("/game/create")
        self.game_id = response.get_json()["game_id"]

    def join_both(self):
        for player_id, color in (("white-player", "white"), ("black-player", "black")):
            response = self.client.post(f"/game/{self.game_id}/join", json={
                "player_id": player_id, "color": color,
            })
            self.assertEqual(response.status_code, 200)

    def test_game_lifecycle_and_invalid_payloads(self):
        self.assertEqual(self.client.get("/health").status_code, 200)
        self.assertEqual(self.client.post(f"/game/{self.game_id}/join", json={"color": "white"}).status_code, 400)
        self.join_both()
        invalid = self.client.post(f"/game/{self.game_id}/move", json={
            "player_id": "white-player", "from": "e2", "to": "e5",
        })
        self.assertEqual(invalid.status_code, 400)
        valid = self.client.post(f"/game/{self.game_id}/move", json={
            "player_id": "white-player", "from": "e2", "to": "e4",
        })
        self.assertEqual(valid.status_code, 200)
        state = valid.get_json()["game_state"]
        self.assertEqual(state["current_turn"], "black")
        self.assertIn("4P3", state["board_state"])
        self.assertEqual(self.client.get(f"/game/{self.game_id}/state").status_code, 200)
        self.assertEqual(self.client.delete(f"/game/{self.game_id}/delete").status_code, 200)
        self.assertEqual(self.client.get(f"/game/{self.game_id}/state").status_code, 404)

    def test_client_cannot_claim_checkmate_or_end_another_game(self):
        self.join_both()
        response = self.client.post(f"/game/{self.game_id}/end", json={
            "player_id": "white-player", "winner": "white", "reason": "checkmate",
        })
        self.assertEqual(response.status_code, 400)
        self.assertIn("Checkmate is determined", response.get_json()["error"])
        unauthorized = self.client.post(f"/game/{self.game_id}/end", json={
            "player_id": "outsider", "winner": "black", "reason": "resignation",
        })
        self.assertEqual(unauthorized.status_code, 400)
        self.assertEqual(unauthorized.get_json()["error"], "Player is not part of this game")
        resign = self.client.post(f"/game/{self.game_id}/end", json={
            "player_id": "white-player", "winner": "black", "reason": "resignation",
        })
        self.assertEqual(resign.status_code, 200)
        self.assertEqual(resign.get_json()["game_state"]["winner"], "black")

    def test_timeout_is_enforced_by_the_server_clock(self):
        self.join_both()
        early = self.client.post(f"/game/{self.game_id}/end", json={
            "winner": "black", "reason": "timeout",
        })
        self.assertEqual(early.status_code, 400)
        session = self.manager.get_session(self.game_id)
        session.turn_started_at = time.monotonic() - 601
        response = self.client.post(f"/game/{self.game_id}/end", json={
            "winner": "black", "reason": "timeout",
        })
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.get_json()["game_state"]["reason"], "timeout")

    def test_draw_agreement_requires_acceptance(self):
        self.join_both()
        self.client.post(f"/game/{self.game_id}/move", json={
            "player_id": "white-player", "from": "e2", "to": "e4",
        })
        offer = self.client.post(f"/game/{self.game_id}/draw-offer", json={"player_id": "white-player"})
        self.assertEqual(offer.status_code, 200)
        accepted = self.client.post(f"/game/{self.game_id}/draw-offer", json={
            "player_id": "black-player", "accept": True,
        })
        self.assertEqual(accepted.status_code, 200)
        self.assertEqual(accepted.get_json()["game_state"]["reason"], "draw_agreement")


if __name__ == "__main__":
    unittest.main()
