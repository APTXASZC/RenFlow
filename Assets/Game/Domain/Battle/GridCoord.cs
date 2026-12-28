using System;
using System.Globalization;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 战棋二维方格坐标（按 Y 升序、X 升序实现确定性比较）。
    /// </summary>
    public readonly struct GridCoord : IEquatable<GridCoord>, IComparable<GridCoord>
    {
        public static readonly GridCoord[] CardinalDirections = new GridCoord[]
        {
            new GridCoord(0, -1),
            new GridCoord(1, 0),
            new GridCoord(0, 1),
            new GridCoord(-1, 0)
        };

        public int X { get; }
        public int Y { get; }

        public GridCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int ManhattanDistance(GridCoord other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
        }

        public bool Equals(GridCoord other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public int CompareTo(GridCoord other)
        {
            int yCmp = Y.CompareTo(other.Y);
            return yCmp != 0 ? yCmp : X.CompareTo(other.X);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1})", X, Y);
        }

        public static GridCoord operator +(GridCoord a, GridCoord b) => new GridCoord(a.X + b.X, a.Y + b.Y);
        public static GridCoord operator -(GridCoord a, GridCoord b) => new GridCoord(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(GridCoord a, GridCoord b) => a.Equals(b);
        public static bool operator !=(GridCoord a, GridCoord b) => !a.Equals(b);
    }
}
