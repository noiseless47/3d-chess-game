namespace ChessModel
{
    public struct MoveInfo
    {
        public Move Move { get; }
        public bool WhiteLeftCastle { get; }
        public bool WhiteRightCastle { get; }
        public bool BlackLeftCastle { get; }
        public bool BlackRightCastle { get; }
        public bool BlackHasCastle { get; }
        public bool WhiteHasCastle { get; }
        public ChessType PieceTypeBeforeMove { get; }
        public bool IsSimulation { get; }
        public int HalfMoveClockBeforeMove { get; }

        public MoveInfo(Move move, bool whiteLeftCastle, bool whiteRightCastle, bool blackLeftCastle, bool blackRightCastle, bool whiteHasCastle, bool blackHasCastle, ChessType pieceTypeBeforeMove, bool isSimulation = false, int halfMoveClockBeforeMove = 0)
        {
            Move = move;
            WhiteLeftCastle = whiteLeftCastle;
            WhiteRightCastle = whiteRightCastle;
            BlackLeftCastle = blackLeftCastle;
            BlackRightCastle = blackRightCastle;
            WhiteHasCastle = whiteHasCastle;
            BlackHasCastle = blackHasCastle;
            PieceTypeBeforeMove = pieceTypeBeforeMove;
            IsSimulation = isSimulation;
            HalfMoveClockBeforeMove = halfMoveClockBeforeMove;
        }

        public MoveInfo(Move move, bool whiteLeftCastle, bool whiteRightCastle, bool blackLeftCastle, bool blackRightCastle, bool whiteHasCastle, bool blackHasCastle)
            : this(move, whiteLeftCastle, whiteRightCastle, blackLeftCastle, blackRightCastle,
                whiteHasCastle, blackHasCastle, move.Piece.Type)
        {
        }
    }
}
