"""HTTP API for online chess games."""

import os

from flask import Flask, jsonify, request
from flask_cors import CORS

from game_session import GameSessionManager


def create_app(session_manager=None):
    app = Flask(__name__)
    CORS(app)
    app.session_manager = session_manager or GameSessionManager()

    def body():
        value = request.get_json(silent=True)
        return value if isinstance(value, dict) else {}

    def error(message, status):
        return jsonify({"success": False, "error": message}), status

    def session_for(game_id):
        session = app.session_manager.get_session(game_id)
        return session, None if session else error("Game not found", 404)

    @app.get("/health")
    def health():
        return jsonify({"status": "healthy"}), 200

    @app.post("/game/create")
    def create_game():
        data = body()
        clock_seconds = data.get("clock_seconds", app.session_manager.clock_seconds)
        increment_seconds = data.get("increment_seconds", app.session_manager.increment_seconds)
        if (isinstance(clock_seconds, bool) or not isinstance(clock_seconds, (int, float)) or
                not 60 <= clock_seconds <= 86400):
            return error("clock_seconds must be between 60 and 86400", 400)
        if (isinstance(increment_seconds, bool) or not isinstance(increment_seconds, (int, float)) or
                not 0 <= increment_seconds <= 3600):
            return error("increment_seconds must be between 0 and 3600", 400)
        game_id = app.session_manager.create_game(clock_seconds, increment_seconds)
        return jsonify({"success": True, "game_id": game_id,
                        "message": "Game created successfully"}), 201

    @app.post("/game/<game_id>/join")
    def join_game(game_id):
        data = body()
        player_id, color = data.get("player_id"), data.get("color")
        if not isinstance(player_id, str) or not player_id.strip():
            return error("player_id is required", 400)
        if color not in ("white", "black"):
            return error("color must be 'white' or 'black'", 400)
        session, failure = session_for(game_id)
        if failure:
            return failure
        if not session.add_player(player_id.strip(), color):
            return error("Color is taken or game is finished", 409)
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.get("/game/<game_id>/state")
    def get_game_state(game_id):
        session, failure = session_for(game_id)
        if failure:
            return failure
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.post("/game/<game_id>/move")
    def make_move(game_id):
        data = body()
        player_id = data.get("player_id")
        if not isinstance(player_id, str) or not player_id.strip():
            return error("player_id is required", 400)
        session, failure = session_for(game_id)
        if failure:
            return failure
        move_error = session.try_add_move(player_id.strip(), {
            "from": data.get("from"), "to": data.get("to"),
            "promotion": data.get("promotion"),
        })
        if move_error:
            return error(move_error, 400)
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.post("/game/<game_id>/claim-draw")
    def claim_draw(game_id):
        data = body()
        player_id = data.get("player_id")
        if not isinstance(player_id, str) or not player_id.strip():
            return error("player_id is required", 400)
        session, failure = session_for(game_id)
        if failure:
            return failure
        claim_error = session.claim_draw(player_id.strip())
        if claim_error:
            return error(claim_error, 400)
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.post("/game/<game_id>/draw-offer")
    def draw_offer(game_id):
        data = body()
        player_id = data.get("player_id")
        accept = data.get("accept", False)
        if not isinstance(player_id, str) or not player_id.strip():
            return error("player_id is required", 400)
        if not isinstance(accept, bool):
            return error("accept must be a boolean", 400)
        session, failure = session_for(game_id)
        if failure:
            return failure
        offer_error = session.offer_draw(player_id.strip(), accept)
        if offer_error:
            return error(offer_error, 400)
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.post("/game/<game_id>/end")
    def end_game(game_id):
        data = body()
        player_id = data.get("player_id")
        winner, reason = data.get("winner"), data.get("reason")
        if not all(isinstance(value, str) and value.strip() for value in (winner, reason)):
            return error("winner and reason are required", 400)
        if player_id is not None and (not isinstance(player_id, str) or not player_id.strip()):
            return error("player_id must be a non-empty string when supplied", 400)
        session, failure = session_for(game_id)
        if failure:
            return failure
        end_error = session.end_game(winner, reason, player_id.strip() if player_id else None)
        if end_error:
            return error(end_error, 400)
        return jsonify({"success": True, "game_state": session.get_game_state()}), 200

    @app.delete("/game/<game_id>/delete")
    def delete_game(game_id):
        if app.session_manager.delete_session(game_id):
            return jsonify({"success": True, "message": "Game deleted"}), 200
        return error("Game not found", 404)

    @app.get("/games")
    def list_games():
        games = app.session_manager.list_active_games()
        return jsonify({"success": True, "games": games, "count": len(games)}), 200

    @app.errorhandler(404)
    def not_found(_error):
        return error("Endpoint not found", 404)

    @app.errorhandler(500)
    def internal_error(_error):
        return error("Internal server error", 500)

    return app


app = create_app()


if __name__ == "__main__":
    port = int(os.environ.get("PORT", "5000"))
    print(f"Chess server listening on http://localhost:{port}")
    app.run(host="0.0.0.0", port=port, debug=False, threaded=True)
