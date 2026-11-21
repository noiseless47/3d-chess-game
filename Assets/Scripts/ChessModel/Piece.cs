using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChessModel
{
    public enum ChessColor
    {
        None,
        White,
        Black
    }

    public enum ChessType
    {
        None,
        Pawn,
        Knight,
        Bishop,
        Rook,
        Queen,
        King
    }

    public static class AddOnType
    {
        public static int Value(this ChessType type)
        {
            return type switch
            {
                ChessType.Pawn => 1,
                ChessType.Knight => 3,
                ChessType.Bishop => 3,
                ChessType.Rook => 5,
                ChessType.Queen => 9,
                ChessType.King => -1,
                ChessType.None => 0,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        public static ChessColor Reverse(this ChessColor color)
        {
            return color switch
            {
                ChessColor.White => ChessColor.Black,
                ChessColor.Black => ChessColor.White,
                _ => throw new ArgumentOutOfRangeException(nameof(color), color, null)
            };
        }
    }

    public class Piece
    {
        public ChessType Type { get; set; }
        public ChessColor Color { get; }
        public int Position { get; private set; }
        public int Value => Type.Value();

        private static ChessBoard Board => ChessBoard.Instance;

        public Piece(ChessColor color, int position, ChessType type)
        {
            Color = color;
            Position = position;
            Type = type;
        }

        public List<Move> GetLegalMoves()
        {
            var list = GetPseudoMoves().Where(move => move.EatenPiece.Type != ChessType.King).ToList();
            list = list.Where(move =>
            {
                Board.Play(move, true);
                var isCheck = Board.IsCheck(Color);
                Board.Unplay();
                return !isCheck;
            }).ToList();

            return list;
        }

        public List<Move> GetAttackingMoves()
        {
            if (Type == ChessType.Pawn)
            {
                int direction = Color == ChessColor.White ? 1 : -1;
                int targetRow = Row + direction;
                var attacks = new List<Move>(2);
                if (targetRow < 0 || targetRow > 7)
                    return attacks;
                if (Column > 0)
                    attacks.Add(new Move(Position, targetRow * 8 + Column - 1, this, Board.GetPiece(targetRow * 8 + Column - 1)));
                if (Column < 7)
                    attacks.Add(new Move(Position, targetRow * 8 + Column + 1, this, Board.GetPiece(targetRow * 8 + Column + 1)));
                return attacks;
            }

            return GetPseudoMoves(false);
        }

        public List<Move> GetPseudoMoves(bool includeCastling = true)
        {
            var legalPlacements = new List<int>();
            var legalMoves = new List<Move>();
            switch (Type)
            {
                case ChessType.Pawn:
                    switch (Color)
                    {
                        case ChessColor.Black:
                            if (Row > 0 && Board.IsEmpty((Row - 1) * 8 + Column))
                            {
                                legalPlacements.Add((Row - 1) * 8 + Column);
                                if (Row == 6 && Board.IsEmpty((Row - 2) * 8 + Column))
                                    legalPlacements.Add((Row - 2) * 8 + Column);
                            }

                            if (Row > 0 && Column != 7)
                            {
                                if (Board.Color((Row - 1) * 8 + Column + 1) == ChessColor.White)
                                    legalPlacements.Add((Row - 1) * 8 + Column + 1);
                                else if (Row == 3 && Board.LastMove != null)
                                {
                                    var move = Board.LastMove;
                                    if (Board.GetPiece(Row * 8 + Column + 1).Type == ChessType.Pawn &&
                                        move.StartPosition / 8 == Row - 2 && move.StartPosition % 8 == Column + 1
                                        && move.EndPosition / 8 == Row && move.EndPosition % 8 == Column + 1)
                                    {
                                        legalMoves.Add(new Move(Position, (Row - 1) * 8 + Column + 1, this,
                                            Board.GetPiece(Row * 8 + Column + 1)));
                                    }
                                }
                            }

                            if (Row > 0 && Column != 0)
                            {
                                if (Board.Color((Row - 1) * 8 + Column - 1) == ChessColor.White)
                                    legalPlacements.Add((Row - 1) * 8 + Column - 1);
                                else if (Row == 3 && Board.LastMove != null)
                                {
                                    var move = Board.LastMove;
                                    if (Board.GetPiece(Row * 8 + Column - 1).Type == ChessType.Pawn &&
                                        move.StartPosition / 8 == Row - 2 && move.StartPosition % 8 == Column - 1
                                        && move.EndPosition / 8 == Row && move.EndPosition % 8 == Column - 1)
                                    {
                                        legalMoves.Add(new Move(Position, (Row - 1) * 8 + Column - 1, this,
                                            Board.GetPiece(Row * 8 + Column - 1)));
                                    }
                                }
                            }
                            break;
                        case ChessColor.White:
                            if (Row < 7 && Board.IsEmpty((Row + 1) * 8 + Column))
                            {
                                legalPlacements.Add((Row + 1) * 8 + Column);
                                if (Row == 1 && Board.IsEmpty((Row + 2) * 8 + Column))
                                    legalPlacements.Add((Row + 2) * 8 + Column);
                            }

                            if (Row < 7 && Column != 7)
                            {
                                if (Board.Color((Row + 1) * 8 + Column + 1) == ChessColor.Black)
                                    legalPlacements.Add((Row + 1) * 8 + Column + 1);
                                else if (Row == 4 && Board.LastMove != null)
                                {
                                    var move = Board.LastMove;
                                    if (Board.GetPiece(Row * 8 + Column + 1).Type == ChessType.Pawn &&
                                        move.StartPosition / 8 == Row + 2 && move.StartPosition % 8 == Column + 1
                                        && move.EndPosition / 8 == Row && move.EndPosition % 8 == Column + 1)
                                    {
                                        legalMoves.Add(new Move(Position, (Row + 1) * 8 + Column + 1, this,
                                            Board.GetPiece(Row * 8 + Column + 1)));
                                    }
                                }
                            }

                            if (Row < 7 && Column != 0)
                            {
                                if (Board.Color((Row + 1) * 8 + Column - 1) == ChessColor.Black)
                                    legalPlacements.Add((Row + 1) * 8 + Column - 1);
                                else if (Row == 4 && Board.LastMove != null)
                                {
                                    var move = Board.LastMove;
                                    if (Board.GetPiece(Row * 8 + Column - 1).Type == ChessType.Pawn &&
                                        move.StartPosition / 8 == Row + 2 && move.StartPosition % 8 == Column - 1
                                        && move.EndPosition / 8 == Row && move.EndPosition % 8 == Column - 1)
                                    {
                                        legalMoves.Add(new Move(Position, (Row + 1) * 8 + Column - 1, this,
                                            Board.GetPiece(Row * 8 + Column - 1)));
                                    }
                                }
                            }

                            break;
                    }


                    break;
                case ChessType.Knight:
                    legalPlacements.AddRange(Enumerable.Range(0, 64).Where(pl =>
                        Math.Abs(pl / 8 - Row) == 1 && Math.Abs(pl % 8 - Column) == 2 ||
                        Math.Abs(pl / 8 - Row) == 2 && Math.Abs(pl % 8 - Column) == 1));

                    legalPlacements = legalPlacements.Where(p => Board.Color(p) != Color).ToList();
                    break;
                case ChessType.Bishop:
                    CheckDiagonals();
                    break;
                case ChessType.Rook:
                    CheckLines();
                    break;
                case ChessType.Queen:
                    CheckDiagonals();
                    CheckLines();
                    break;
                case ChessType.King:
                    if (Column != 7) Check(Row * 8 + Column + 1);
                    if (Column != 0) Check(Row * 8 + Column - 1);
                    if (Row != 7) Check((Row + 1) * 8 + Column);
                    if (Row != 0) Check((Row - 1) * 8 + Column);

                    if (Column != 7 && Row != 7) Check((Row + 1) * 8 + Column + 1);
                    if (Column != 0 && Row != 7) Check((Row + 1) * 8 + Column - 1);
                    if (Column != 0 && Row != 0) Check((Row - 1) * 8 + Column - 1);
                    if (Column != 7 && Row != 0) Check((Row - 1) * 8 + Column + 1);

                    if (includeCastling) switch (Color)
                    {
                        case ChessColor.Black:
                            if (Board.BlackLeftCastle && Board.GetPiece(60).Type == ChessType.King &&
                                Board.GetPiece(56).Type == ChessType.Rook && Board.GetPiece(56).Color == Color &&
                                !Board.IsCheck(Color) && !Board.IsThreatening(59, Color.Reverse()) &&
                                !Board.IsThreatening(58, Color.Reverse()) && Board.IsEmpty(57)
                                                      && Board.IsEmpty(58)
                                                      && Board.IsEmpty(59))
                                legalPlacements.Add(58);

                            if (Board.BlackRightCastle && Board.GetPiece(60).Type == ChessType.King &&
                                Board.GetPiece(63).Type == ChessType.Rook && Board.GetPiece(63).Color == Color &&
                                !Board.IsCheck(Color) && !Board.IsThreatening(61, Color.Reverse()) &&
                                !Board.IsThreatening(62, Color.Reverse()) && Board.IsEmpty(61)
                                                       && Board.IsEmpty(62))
                                legalPlacements.Add(62);
                            break;
                        case ChessColor.White:
                            if (Board.WhiteLeftCastle && Board.GetPiece(4).Type == ChessType.King &&
                                Board.GetPiece(0).Type == ChessType.Rook && Board.GetPiece(0).Color == Color &&
                                !Board.IsCheck(Color) && !Board.IsThreatening(3, Color.Reverse()) &&
                                !Board.IsThreatening(2, Color.Reverse()) && Board.IsEmpty(1)
                                                      && Board.IsEmpty(2)
                                                      && Board.IsEmpty(3))
                                legalPlacements.Add(2);

                            if (Board.WhiteRightCastle && Board.GetPiece(7).Type == ChessType.Rook &&
                                Board.GetPiece(7).Color == Color && !Board.IsCheck(Color) &&
                                !Board.IsThreatening(5, Color.Reverse()) && !Board.IsThreatening(6, Color.Reverse()) &&
                                Board.IsEmpty(5)
                                                       && Board.IsEmpty(6))
                                legalPlacements.Add(6);
                            break;
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            void CheckDiagonals()
            {
                // Top-Right (+9)
                for (var i = Position + 9; i < 64; i += 9)
                {
                    if (Math.Abs(Row - i / 8) != Math.Abs(Column - i % 8)) break; // Prevent wrapping
                    if (Check(i)) break;
                }

                // Top-Left (+7)
                for (var i = Position + 7; i < 64; i += 7)
                {
                    if (Math.Abs(Row - i / 8) != Math.Abs(Column - i % 8)) break; // Prevent wrapping
                    if (Check(i)) break;
                }

                // Bottom-Right (-7)
                for (var i = Position - 7; i >= 0; i -= 7)
                {
                    if (Math.Abs(Row - i / 8) != Math.Abs(Column - i % 8)) break; // Prevent wrapping
                    if (Check(i)) break;
                }

                // Bottom-Left (-9)
                for (var i = Position - 9; i >= 0; i -= 9)
                {
                    if (Math.Abs(Row - i / 8) != Math.Abs(Column - i % 8)) break; // Prevent wrapping
                    if (Check(i)) break;
                }
            }

            void CheckLines()
            {
                for (var i = Position + 1; i < Row * 8 + 8; i++)
                {
                    if (Check(i)) break;
                }

                for (var i = Position - 1; i >= Row * 8; i--)
                {
                    if (Check(i)) break;
                }

                for (var i = Position + 8; i < 64; i += 8)
                {
                    if (Check(i)) break;
                }

                for (var i = Position - 8; i >= 0; i -= 8)
                {
                    if (Check(i)) break;
                }
            }

            bool Check(int position)
            {
                if (Board.IsEmpty(position))
                {
                    legalPlacements.Add(position);
                    return false;
                }

                if (Board.Color(position) != Color)
                    legalPlacements.Add(position);
                return true;
            }

            legalMoves.AddRange(legalPlacements.Select(position =>
                new Move(Position, position, this, Board.GetPiece(position))));
            return legalMoves;
        }

        private int Row => Position / 8;
        private int Column => Position % 8;

        public void MoveTo(int newPosition)
        {
            Position = newPosition;
        }

        public override string ToString()
        {
            return Position + ", " + Type + ", " + Color;
        }
    }
}
