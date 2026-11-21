using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessModel;
using Exploder;
using Exploder.Utils;
using UnityEngine;

public class BoardManager : MonoBehaviour{
    private TileManager _tileManager;
    private PieceManager _pieceManager;
    private ObjectPool _objectPool;
    public PromotionUIScript _promotionScript;
    public EndGameUI EndGameUI;
    [SerializeField, Min(1f)] private float startingClockMinutes = 10f;
    [SerializeField, Min(0f)] private float startingClockIncrementSeconds;
    public float StartingClockMinutes => startingClockMinutes;
    public int StartingClockIncrementSeconds => Mathf.RoundToInt(startingClockIncrementSeconds);

    public void SetTimeControl(float minutes, int incrementSeconds)
    {
        startingClockMinutes = Mathf.Clamp(minutes, 1f / 60f, 1440f);
        startingClockIncrementSeconds = Mathf.Clamp(incrementSeconds, 0, 3600);
    }

    private ChessBoard _chessBoard;
    private GameHUD _gameHUD;

    private Dictionary<ChessColor, Player.Player> _players;

    private List<Move> _legalMoves;

    public static bool _humainPlayer;
    private bool _firstClick;
    
    public bool playing { get; set; }
    private bool paused;
    private bool _advanceTurnPending;

    public GameObject whiteCam;
    public GameObject menuCam;

    private Dictionary<Piece, GameObject> _map;
    private Move _pendingPromotionMove;
    private bool _promotionPending;

    // Online multiplayer gating: when true, only allow localHumanColor to move
    [NonSerialized] public bool onlineMultiplayer = false;
    [NonSerialized] public ChessColor localHumanColor = ChessColor.White;

    private void Start()
    {
        _tileManager = GetComponentInChildren<TileManager>();
        _pieceManager = GetComponentInChildren<PieceManager>();
        _objectPool = GetComponentInChildren<ObjectPool>();

        _chessBoard = new ChessBoard(this);
        _chessBoard.Rock += RockDone;

        _gameHUD = GetComponent<GameHUD>();
        if (_gameHUD == null)
            _gameHUD = gameObject.AddComponent<GameHUD>();
        _gameHUD.Initialize(_chessBoard, startingClockMinutes);
        _gameHUD.OnFlagFall += HandleClockExpired;
        _gameHUD.OnBoardViewToggleRequested += SwapCam;
        _gameHUD.OnQuitToMainMenuRequested += ReturnToMainMenu;
        
        _map = new Dictionary<Piece, GameObject>(32);

        _humainPlayer = false;
        _firstClick = true;

        playing = false;
        paused = true;
        _advanceTurnPending = false;

        _legalMoves = new List<Move>();
        
        _chessBoard.InitializeBoard();
        
        foreach (var piece in _chessBoard.Board)
        {
            if (piece.Type != ChessType.None)
                _map.Add(piece, createPieceOnPlacement(piece.Type, piece.Color, piece.Position));   
            if(piece.Color == ChessColor.Black) _map[piece].transform.Rotate(0,180,0);
        }
        
    }

    private void SwapCam()
    {
        if (whiteCam != null)
            whiteCam.SetActive(!whiteCam.activeInHierarchy);
    }

    private void ReturnToMainMenu()
    {
        MainMenuScpirt menu = FindAnyObjectByType<MainMenuScpirt>();
        if (menu != null)
            menu.BackToMenu();
    }

    public void RestartGame()
    {
        _chessBoard.InitializeBoard();
        _gameHUD.BeginMatch(startingClockMinutes, onlineMultiplayer, StartingClockIncrementSeconds);
        if (onlineMultiplayer)
            _gameHUD.UseServerClock();
        
        FragmentPool.Instance.DeactivateFragments();
        FragmentPool.Instance.DestroyFragments();
        FragmentPool.Instance.Reset(ExploderSingleton.Instance.Params);
       
        foreach (var piece in _map)
        {
                piece.Value.SetActive(false);
        }
        _promotionPending = false;
        _pendingPromotionMove = null;

        _humainPlayer = false;
        _legalMoves.Clear();
        _tileManager.updateLegalMoves(_legalMoves);
        _firstClick = true;

        _map.Clear();
        foreach (var piece in _chessBoard.Board)
        {
            if (piece.Type == ChessType.None) continue;
            GameObject gameObjectPiece = createPieceOnPlacement(piece.Type, piece.Color, piece.Position);
            var piecePieces = gameObjectPiece.GetComponent<PiecePieces>();
            if (piecePieces != null) piecePieces.ResetMovement();
            if (piece.Color == ChessColor.Black) gameObjectPiece.transform.Rotate(0f, 180f, 0f);
            _map.Add(piece, gameObjectPiece);
        }
        playing = true;
        paused = false;
        _advanceTurnPending = false;
    }

    public void InitialisePlay(Dictionary<ChessColor, Player.Player> players)
    {
        if (players[ChessColor.White] != null && players[ChessColor.Black] == null)
        {
            // whiteCam.SetActive(false); // Commented out to prevent black screen if no invalid camera is available.
        }

        _players = players;
        _gameHUD.BeginMatch(startingClockMinutes, onlineMultiplayer, StartingClockIncrementSeconds);
        
        menuCam.SetActive(false);
        AudioSource matchAudio = GetComponent<AudioSource>();
        if (matchAudio != null && matchAudio.enabled && matchAudio.gameObject.activeInHierarchy)
            matchAudio.Play();
        playing = true;
        paused = true;
        _advanceTurnPending = false;

        // In online multiplayer, pin camera to local player color
        if (onlineMultiplayer)
        {
            whiteCam.SetActive(localHumanColor == ChessColor.White);
        }
    }

    private void MovePiece(GameObject piece, Move move, bool rock = false)
    {
        int position = move.EndPosition;
        if (move.Eat)
        {
            _pieceManager.AttackWithPiece(piece, _tileManager.getCoordinatesByTilePlacement(position), _tileManager.getCoordinatesByTilePlacement(move.EatenPiece.Position), _map[move.EatenPiece]);
        }
        else
        {
            _pieceManager.MovePiece(piece, _tileManager.getCoordinatesByTilePlacement(position), rock);
        }
    }

    // Raised whenever a local human move is made (after applying to board)
    public event Action<Move> OnLocalMoveMade;
    public event Action<Move, ChessType> OnLocalMoveMadeWithPromotion;

    private void NotifyLocalMoveMade(Move move)
    {
        bool isPromotion = move.Piece.Type == ChessType.Pawn &&
                           (move.EndPosition / 8 == 0 || move.EndPosition / 8 == 7);
        if (isPromotion)
        {
            _pendingPromotionMove = move;
        }
        else
        {
            OnLocalMoveMade?.Invoke(move);
            OnLocalMoveMadeWithPromotion?.Invoke(move, ChessType.None);
        }
    }

    public void ClickTile(int placement)
    {
        if (!_humainPlayer || !playing) return;

        if (_firstClick)
        {
            if ((_legalMoves = _chessBoard.GetMoveFromPosition(placement)).Any())
            {
                _firstClick = false;
            }
        }
        else
        {
            _legalMoves = _legalMoves.Where(move => move.EndPosition.Equals(placement)).ToList();
            if (_legalMoves.Count == 1)
            {
                var move = _legalMoves[0];
                _humainPlayer = false;
                RegisterCapture(move);
                _chessBoard.Play(move);
                MovePiece(_map[move.Piece], move);
                NotifyLocalMoveMade(move);
                if (!_promotionPending)
                    AddLocalIncrement(move.Piece.Color);
                _legalMoves.Clear();
                _firstClick = true;
                if (!_promotionPending)
                    _advanceTurnPending = true;
            }
            else
            {
                _legalMoves = _chessBoard.GetMoveFromPosition(placement);
            }
        }
        
        _tileManager.updateLegalMoves(_legalMoves);
    }

    private GameObject createPieceOnPlacement(ChessType pieceType, ChessColor color, int position)
    {
        var pieceObject = _objectPool.getPooledPiece(pieceType, color, _tileManager.getCoordinatesByTilePlacement(position));
        return pieceObject;
    }

    public void NextTurn()
    {
        if (paused || _promotionPending)
        {
            return;
        }

        var nextToPlay = _chessBoard.NextToPlay;
        

        var currentPlayer = _players[nextToPlay];
        if (currentPlayer == null){
            // Pin camera to local color in online mode, else follow turn
            whiteCam.SetActive(!onlineMultiplayer ? (nextToPlay == ChessColor.White) : (localHumanColor == ChessColor.White));
            // In online mode, only allow human input for the local player's color
            _humainPlayer = !onlineMultiplayer || (nextToPlay == localHumanColor);
        }
        else
        {
            var move = currentPlayer.GetDesiredMove();
            RegisterCapture(move);
            _chessBoard.Play(move);
            MovePiece(_map[move.Piece], move);
            NotifyLocalMoveMade(move);
            if (!_promotionPending)
                AddLocalIncrement(move.Piece.Color);
            if (!_promotionPending)
                _advanceTurnPending = true;
        }
    }

    private void Update()
    {
        if (playing && paused)
        {
            paused = false;
            NextTurn();
        }
        
        if (!playing && !paused)
        {
            paused = true;
        }

        if (playing && !paused && _advanceTurnPending)
        {
            _advanceTurnPending = false;
            NextTurn();
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            SwapCam();       
            //Debug.Log(_chessBoard.GetEvaluationScore());
        }

        if (_gameHUD != null && _chessBoard != null)
            _gameHUD.Tick(Time.deltaTime, playing && !paused,
                _promotionPending && _pendingPromotionMove != null
                    ? _pendingPromotionMove.Piece.Color
                    : _chessBoard.NextToPlay);
    }

    private void HandleClockExpired(ChessColor flaggedColor)
    {
        if (!playing)
            return;

        playing = false;
        paused = true;
        var winner = flaggedColor.Reverse();
        if (_chessBoard.HasMatingMaterial(winner))
        {
            _gameHUD.Finish($"{winner.ToString().ToUpperInvariant()} WINS ON TIME");
            EndGameUI.EndGameWin(winner);
        }
        else
        {
            _gameHUD.Finish("DRAW ON TIME · INSUFFICIENT MATERIAL");
            EndGameUI.EndGameDraw("Draw on time");
        }

        OnClockExpired?.Invoke(flaggedColor);
    }

    public event Action<ChessColor> OnClockExpired;

    public void SetOnlineClock(float whiteSeconds, float blackSeconds,
        float clockSeconds = 0f, float incrementSeconds = 0f)
    {
        if (_gameHUD != null)
        {
            _gameHUD.SetServerClock(whiteSeconds, blackSeconds);
            if (clockSeconds > 0f)
                _gameHUD.SetServerTimeControl(clockSeconds, incrementSeconds);
        }
    }

    private void AddLocalIncrement(ChessColor color)
    {
        if (!onlineMultiplayer)
            _gameHUD?.AddIncrement(color);
    }

    public void ShowOnlineResult(string winner, string reason)
    {
        playing = false;
        paused = true;
        if (winner == "draw")
        {
            _gameHUD.Finish(reason == "timeout" ? "DRAW ON TIME" : "DRAW");
            EndGameUI.EndGameDraw(reason == "timeout" ? "Draw on time" : "Draw");
        }
        else
        {
            var winningColor = winner == "white" ? ChessColor.White : ChessColor.Black;
            var result = reason == "timeout" ? $"{winner.ToUpperInvariant()} WINS ON TIME" :
                $"{winner.ToUpperInvariant()} WINS";
            _gameHUD.Finish(result);
            EndGameUI.EndGameWin(winningColor);
        }
    }

    public void EndGameDraw(string reason)
    {
        playing = false;
        paused = true;
        _gameHUD?.Finish("DRAW");
        if (EndGameUI != null)
            EndGameUI.EndGameDraw(reason);
    }

    public void HideMatchHUD()
    {
        if (_gameHUD != null)
            _gameHUD.Hide();
    }

    public void SetMatchHUDVisible(bool visible)
    {
        if (_gameHUD != null)
            _gameHUD.SetVisible(visible);
    }

    private void RockDone(object sender, Move move)
    {
        MovePiece(_map[move.Piece], move, true);
    }

    // Apply a remote move coming from the server
    public void ApplyRemoteMove(int startPosition, int endPosition, ChessType promotionType = ChessType.Queen)
    {
        var piece = _chessBoard.Board[startPosition];
        if (piece == null || piece.Type == ChessType.None)
            return;
        var legal = piece.GetLegalMoves();
        var move = legal.FirstOrDefault(m => m.EndPosition == endPosition);
        if (move == null)
        {
            Debug.LogWarning($"Rejected illegal remote chess move {startPosition} -> {endPosition}.");
            return;
        }
        bool isPromotion = piece.Type == ChessType.Pawn && (endPosition / 8 == 0 || endPosition / 8 == 7);
        RegisterCapture(move);
        _chessBoard.Play(move, false, isPromotion ? promotionType : ChessType.None);
        MovePiece(_map[move.Piece], move);
        if (isPromotion)
            QueuePromotionVisual(piece, promotionType);
    }

    private void RegisterCapture(Move move)
    {
        if (move?.EatenPiece == null || move.EatenPiece.Type == ChessType.None)
            return;
        _gameHUD?.AddCapturedPiece(move.Piece.Color, move.EatenPiece.Color, move.EatenPiece.Type);
    }

    private void QueuePromotionVisual(Piece piece, ChessType promotionType)
    {
        StartCoroutine(PromoteVisualAfterMove(piece, promotionType));
    }

    private IEnumerator PromoteVisualAfterMove(Piece piece, ChessType promotionType)
    {
        var pieceObject = _map[piece];
        var piecePieces = pieceObject.GetComponent<PiecePieces>();
        if (piecePieces != null)
            yield return new WaitUntil(() => piecePieces._arrived);
        pieceObject.SetActive(false);
        _map[piece] = _objectPool.getPooledPiece(promotionType, piece.Color,
            _tileManager.getCoordinatesByTilePlacement(piece.Position));
    }

    public void Promotion(Piece piece)
    {
        _promotionPending = true;
        StartCoroutine(PromotionWait(piece));
    }

    private IEnumerator PromotionWait(Piece piece)
    {
        _humainPlayer = false;
        _legalMoves.Clear();
        _tileManager.updateLegalMoves(_legalMoves);

        yield return null;
        if (!_map.TryGetValue(piece, out GameObject pawnObject) || pawnObject == null)
        {
            GivePromotion(piece, ChessType.Queen);
            yield break;
        }

        PiecePieces animation = pawnObject.GetComponent<PiecePieces>();
        if (animation != null)
            yield return new WaitUntil(() => animation == null || animation._arrived);

        if (_players != null && _players.TryGetValue(piece.Color, out Player.Player promotingPlayer) &&
            promotingPlayer != null)
        {
            GivePromotion(piece, ChessType.Queen);
            yield break;
        }

        if (_promotionScript != null)
            _promotionScript.show(piece);
        else
            GivePromotion(piece, ChessType.Queen);
    }

    public void GivePromotion(Piece piece, ChessType chessType)
    {
        if (piece == null || !_map.TryGetValue(piece, out GameObject pawnObject) || pawnObject == null)
            return;
        if (chessType != ChessType.Bishop && chessType != ChessType.Rook &&
            chessType != ChessType.Queen && chessType != ChessType.Knight)
            chessType = ChessType.Queen;

        pawnObject.SetActive(false);
        _map[piece] = _objectPool.getPooledPiece(chessType, piece.Color,
            _tileManager.getCoordinatesByTilePlacement(piece.Position));

        bool isCompletingLocalPromotion = _pendingPromotionMove != null && _pendingPromotionMove.Piece == piece;
        _chessBoard.PromotePawn(piece, chessType);
        if (isCompletingLocalPromotion)
            _chessBoard.CompletePendingPromotion();
        _tileManager.updateLegalMoves(new List<Move>());
        _promotionPending = false;

        if (isCompletingLocalPromotion)
        {
            AddLocalIncrement(piece.Color);
            var promotedMove = _pendingPromotionMove;
            _pendingPromotionMove = null;
            _chessBoard.EvaluateGameEnd(promotedMove.Piece);
            OnLocalMoveMade?.Invoke(promotedMove);
            OnLocalMoveMadeWithPromotion?.Invoke(promotedMove, chessType);
            if (_chessBoard.IsCheckMate || _chessBoard.IsDraw())
            {
                playing = false;
                paused = true;
                return;
            }
        }

        playing = true;
        paused = false;
        NextTurn();
    }

    public void EndGameWin(ChessColor color, Piece piece)
    {
        StartCoroutine(EndGameWin2(color, piece));
    }
    
    public void EndGameNull(Piece piece)
    {
        StartCoroutine(EndGameNull2(piece));
    }

    private IEnumerator EndGameWin2(ChessColor color, Piece piece)
    {
        playing = false;
        _gameHUD.Finish($"{color.ToString().ToUpperInvariant()} WINS");
        yield return new WaitForSeconds(1f);
        
        PiecePieces piecePieces = _map[piece].GetComponent<PiecePieces>();
        if (piecePieces != null)
        {
            yield return new WaitUntil(() => piecePieces._arrived);
        }
        
        EndGameUI.EndGameWin(color);
    }

    private IEnumerator EndGameNull2(Piece piece)
    {
        playing = false;
        _gameHUD.Finish("DRAW");
        yield return new WaitForSeconds(1f);
        
        PiecePieces piecePieces = _map[piece].GetComponent<PiecePieces>();
        if (piecePieces != null)
        {
            yield return new WaitUntil(() => piecePieces._arrived);
        }
        
        EndGameUI.EndGameNull();
    }
}
