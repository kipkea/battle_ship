using System;
using System.Collections.Generic;

namespace Battleship.Core
{
    public enum ShipType
    {
        Carrier = 0,     // 5 cells - เรือบรรทุกเครื่องบิน
        Battleship = 1,  // 4 cells - เรือประจัญบาน
        Cruiser = 2,     // 3 cells - เรือลาดตระเวน
        Submarine = 3,   // 3 cells - เรือดำน้ำ
        Destroyer = 4    // 2 cells - เรือพิฆาต
    }

    public enum Orientation
    {
        Horizontal = 0, // +X
        Vertical = 1    // +Y
    }

    public enum CellState
    {
        Empty = 0,
        Ship = 1,
        Miss = 2,
        Hit = 3,
        Sunk = 4
    }

    public enum ShotOutcome
    {
        Invalid = 0,
        AlreadyShot = 1,
        Miss = 2,
        Hit = 3,
        Sunk = 4,
        Victory = 5
    }

    [Serializable]
    public struct GridCoord : IEquatable<GridCoord>
    {
        public int x;
        public int y;

        public GridCoord(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public bool Equals(GridCoord other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => (x * 397) ^ y;
        public override string ToString() => $"{(char)('A' + x)}{y + 1}";
    }

    /// <summary>
    /// Immutable International Battleship Rules (Hasbro / Classic 10x10 Standard).
    /// Admin mode cannot modify board dimensions, fleet composition, or ship lengths.
    /// </summary>
    public static class BattleshipRules
    {
        public const int BoardSize = 10;
        public const int TotalFleetCells = 17; // 5 + 4 + 3 + 3 + 2

        public static readonly ShipType[] StandardFleet =
        {
            ShipType.Carrier,
            ShipType.Battleship,
            ShipType.Cruiser,
            ShipType.Submarine,
            ShipType.Destroyer
        };

        public static int GetShipLength(ShipType type)
        {
            switch (type)
            {
                case ShipType.Carrier: return 5;
                case ShipType.Battleship: return 4;
                case ShipType.Cruiser: return 3;
                case ShipType.Submarine: return 3;
                case ShipType.Destroyer: return 2;
                default: return 2;
            }
        }

        public static string GetShipDisplayName(ShipType type)
        {
            switch (type)
            {
                case ShipType.Carrier: return "Carrier (เรือบรรทุกเครื่องบิน)";
                case ShipType.Battleship: return "Battleship (เรือประจัญบาน)";
                case ShipType.Cruiser: return "Cruiser (เรือลาดตระเวน)";
                case ShipType.Submarine: return "Submarine (เรือดำน้ำ)";
                case ShipType.Destroyer: return "Destroyer (เรือพิฆาต)";
                default: return type.ToString();
            }
        }

        public static string GetShipShortName(ShipType type)
        {
            switch (type)
            {
                case ShipType.Carrier: return "Carrier (5)";
                case ShipType.Battleship: return "Battleship (4)";
                case ShipType.Cruiser: return "Cruiser (3)";
                case ShipType.Submarine: return "Submarine (3)";
                case ShipType.Destroyer: return "Destroyer (2)";
                default: return type.ToString();
            }
        }

        public static bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < BoardSize && y >= 0 && y < BoardSize;
        }
    }

    [Serializable]
    public class ShipPlacement
    {
        public ShipType Type;
        public int OriginX;
        public int OriginY;
        public Orientation Orientation;
        public int Length => BattleshipRules.GetShipLength(Type);
        public HashSet<GridCoord> HitCells { get; } = new HashSet<GridCoord>();
        public bool IsSunk => HitCells.Count >= Length;

        public ShipPlacement(ShipType type, int originX, int originY, Orientation orientation)
        {
            Type = type;
            OriginX = originX;
            OriginY = originY;
            Orientation = orientation;
        }

        public List<GridCoord> GetCells()
        {
            var cells = new List<GridCoord>(Length);
            for (int i = 0; i < Length; i++)
            {
                int cx = Orientation == Orientation.Horizontal ? OriginX + i : OriginX;
                int cy = Orientation == Orientation.Vertical ? OriginY + i : OriginY;
                cells.Add(new GridCoord(cx, cy));
            }
            return cells;
        }

        public bool Occupies(int x, int y)
        {
            if (Orientation == Orientation.Horizontal)
                return y == OriginY && x >= OriginX && x < OriginX + Length;
            return x == OriginX && y >= OriginY && y < OriginY + Length;
        }
    }

    public struct ShotResult
    {
        public int X;
        public int Y;
        public ShotOutcome Outcome;
        public ShipType SunkShipType;
        public ShipPlacement SunkShip;
    }

    /// <summary>
    /// 10x10 Battleship board state enforcing standard international rules.
    /// </summary>
    public class BoardModel
    {
        private readonly CellState[,] _cells = new CellState[BattleshipRules.BoardSize, BattleshipRules.BoardSize];
        private readonly Dictionary<ShipType, ShipPlacement> _ships = new Dictionary<ShipType, ShipPlacement>();

        public int TotalShotsFired { get; private set; }
        public int TotalHits { get; private set; }

        public IReadOnlyDictionary<ShipType, ShipPlacement> Ships => _ships;

        public void Clear()
        {
            Array.Clear(_cells, 0, _cells.Length);
            _ships.Clear();
            TotalShotsFired = 0;
            TotalHits = 0;
        }

        public CellState GetCell(int x, int y)
        {
            if (!BattleshipRules.IsInBounds(x, y)) return CellState.Empty;
            return _cells[x, y];
        }

        public void SetObservedCell(int x, int y, CellState state)
        {
            if (BattleshipRules.IsInBounds(x, y))
                _cells[x, y] = state;
        }

        public bool HasShip(ShipType type) => _ships.ContainsKey(type);

        public bool IsFleetComplete()
        {
            foreach (var shipType in BattleshipRules.StandardFleet)
            {
                if (!_ships.ContainsKey(shipType)) return false;
            }
            return true;
        }

        public bool CanPlaceShip(ShipType type, int originX, int originY, Orientation orientation)
        {
            int len = BattleshipRules.GetShipLength(type);
            for (int i = 0; i < len; i++)
            {
                int cx = orientation == Orientation.Horizontal ? originX + i : originX;
                int cy = orientation == Orientation.Vertical ? originY + i : originY;
                if (!BattleshipRules.IsInBounds(cx, cy))
                    return false;

                // Allow replacing the same ship type in place
                if (_cells[cx, cy] == CellState.Ship)
                {
                    if (!_ships.TryGetValue(type, out var existing) || !existing.Occupies(cx, cy))
                        return false;
                }
            }
            return true;
        }

        public bool PlaceShip(ShipType type, int originX, int originY, Orientation orientation)
        {
            if (!CanPlaceShip(type, originX, originY, orientation))
                return false;

            RemoveShip(type);

            var placement = new ShipPlacement(type, originX, originY, orientation);
            _ships[type] = placement;
            foreach (var c in placement.GetCells())
            {
                _cells[c.x, c.y] = CellState.Ship;
            }
            return true;
        }

        public void RemoveShip(ShipType type)
        {
            if (!_ships.TryGetValue(type, out var existing)) return;
            foreach (var c in existing.GetCells())
            {
                if (_cells[c.x, c.y] == CellState.Ship)
                    _cells[c.x, c.y] = CellState.Empty;
            }
            _ships.Remove(type);
        }

        public void AutoPlaceFleet(Random rng = null)
        {
            rng ??= new Random();
            Clear();

            foreach (var shipType in BattleshipRules.StandardFleet)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 500; attempt++)
                {
                    var orientation = rng.Next(2) == 0 ? Orientation.Horizontal : Orientation.Vertical;
                    int len = BattleshipRules.GetShipLength(shipType);
                    int maxX = orientation == Orientation.Horizontal ? BattleshipRules.BoardSize - len : BattleshipRules.BoardSize - 1;
                    int maxY = orientation == Orientation.Vertical ? BattleshipRules.BoardSize - len : BattleshipRules.BoardSize - 1;
                    int x = rng.Next(0, maxX + 1);
                    int y = rng.Next(0, maxY + 1);

                    if (PlaceShip(shipType, x, y, orientation))
                    {
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    // Deterministic fallback scan
                    for (int y = 0; y < BattleshipRules.BoardSize && !placed; y++)
                    {
                        for (int x = 0; x < BattleshipRules.BoardSize && !placed; x++)
                        {
                            if (PlaceShip(shipType, x, y, Orientation.Horizontal) ||
                                PlaceShip(shipType, x, y, Orientation.Vertical))
                            {
                                placed = true;
                            }
                        }
                    }
                }
            }
        }

        public ShotResult ReceiveShot(int x, int y)
        {
            if (!BattleshipRules.IsInBounds(x, y))
            {
                return new ShotResult { X = x, Y = y, Outcome = ShotOutcome.Invalid };
            }

            var current = _cells[x, y];
            if (current == CellState.Miss || current == CellState.Hit || current == CellState.Sunk)
            {
                return new ShotResult { X = x, Y = y, Outcome = ShotOutcome.AlreadyShot };
            }

            TotalShotsFired++;

            if (current == CellState.Empty)
            {
                _cells[x, y] = CellState.Miss;
                return new ShotResult { X = x, Y = y, Outcome = ShotOutcome.Miss };
            }

            // Hit a ship
            TotalHits++;
            _cells[x, y] = CellState.Hit;

            ShipPlacement hitShip = null;
            foreach (var kv in _ships)
            {
                if (kv.Value.Occupies(x, y))
                {
                    hitShip = kv.Value;
                    hitShip.HitCells.Add(new GridCoord(x, y));
                    break;
                }
            }

            if (hitShip != null && hitShip.IsSunk)
            {
                foreach (var c in hitShip.GetCells())
                {
                    _cells[c.x, c.y] = CellState.Sunk;
                }

                bool allSunk = AllShipsSunk();
                return new ShotResult
                {
                    X = x,
                    Y = y,
                    Outcome = allSunk ? ShotOutcome.Victory : ShotOutcome.Sunk,
                    SunkShipType = hitShip.Type,
                    SunkShip = hitShip
                };
            }

            return new ShotResult { X = x, Y = y, Outcome = ShotOutcome.Hit };
        }

        public bool AllShipsSunk()
        {
            if (_ships.Count == 0) return false;
            foreach (var ship in _ships.Values)
            {
                if (!ship.IsSunk) return false;
            }
            return true;
        }

        public int RemainingShipsCount()
        {
            int count = 0;
            foreach (var ship in _ships.Values)
            {
                if (!ship.IsSunk) count++;
            }
            return count;
        }

        public List<int> GetRemainingShipLengths()
        {
            var list = new List<int>();
            foreach (var ship in _ships.Values)
            {
                if (!ship.IsSunk) list.Add(ship.Length);
            }
            return list;
        }
    }
}
