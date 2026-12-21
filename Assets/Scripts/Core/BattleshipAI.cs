using System;
using System.Collections.Generic;

namespace Battleship.Core
{
    public enum AIDifficulty
    {
        Easy = 0,   // Random
        Medium = 1, // Hunt & Target
        Hard = 2    // Probability Density + Target Focus
    }

    public class BattleshipAI
    {
        private readonly AIDifficulty _difficulty;
        private readonly Random _rng = new Random();
        private readonly CellState[,] _knownBoard = new CellState[BattleshipRules.BoardSize, BattleshipRules.BoardSize];
        private readonly List<GridCoord> _activeHits = new List<GridCoord>();
        private readonly Queue<GridCoord> _targetQueue = new Queue<GridCoord>();
        private readonly List<ShipType> _remainingEnemyShips = new List<ShipType>(BattleshipRules.StandardFleet);

        public BattleshipAI(AIDifficulty difficulty)
        {
            _difficulty = difficulty;
        }

        public void Reset()
        {
            Array.Clear(_knownBoard, 0, _knownBoard.Length);
            _activeHits.Clear();
            _targetQueue.Clear();
            _remainingEnemyShips.Clear();
            _remainingEnemyShips.AddRange(BattleshipRules.StandardFleet);
        }

        public GridCoord ChooseNextShot()
        {
            switch (_difficulty)
            {
                case AIDifficulty.Easy:
                    return ChooseRandomShot();
                case AIDifficulty.Medium:
                    return ChooseHuntTargetShot();
                case AIDifficulty.Hard:
                default:
                    return ChooseProbabilityShot();
            }
        }

        public void NotifyShotResult(ShotResult result)
        {
            if (!BattleshipRules.IsInBounds(result.X, result.Y)) return;

            if (result.Outcome == ShotOutcome.Miss)
            {
                _knownBoard[result.X, result.Y] = CellState.Miss;
            }
            else if (result.Outcome == ShotOutcome.Hit)
            {
                _knownBoard[result.X, result.Y] = CellState.Hit;
                var coord = new GridCoord(result.X, result.Y);
                if (!_activeHits.Contains(coord))
                    _activeHits.Add(coord);
                EnqueueNeighbors(result.X, result.Y);
            }
            else if (result.Outcome == ShotOutcome.Sunk || result.Outcome == ShotOutcome.Victory)
            {
                _remainingEnemyShips.Remove(result.SunkShipType);
                if (result.SunkShip != null)
                {
                    foreach (var c in result.SunkShip.GetCells())
                    {
                        _knownBoard[c.x, c.y] = CellState.Sunk;
                        _activeHits.Remove(c);
                    }
                }
                else
                {
                    _knownBoard[result.X, result.Y] = CellState.Sunk;
                    _activeHits.Remove(new GridCoord(result.X, result.Y));
                }

                // Rebuild queue for any remaining unsunk hits
                _targetQueue.Clear();
                foreach (var h in _activeHits)
                {
                    EnqueueNeighbors(h.x, h.y);
                }
            }
        }

        private bool IsUnknown(int x, int y)
        {
            return BattleshipRules.IsInBounds(x, y) && _knownBoard[x, y] == CellState.Empty;
        }

        private void EnqueueNeighbors(int x, int y)
        {
            var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            foreach (var (dx, dy) in dirs)
            {
                int nx = x + dx;
                int ny = y + dy;
                if (IsUnknown(nx, ny))
                    _targetQueue.Enqueue(new GridCoord(nx, ny));
            }
        }

        private GridCoord ChooseRandomShot()
        {
            var candidates = new List<GridCoord>();
            for (int x = 0; x < BattleshipRules.BoardSize; x++)
            {
                for (int y = 0; y < BattleshipRules.BoardSize; y++)
                {
                    if (_knownBoard[x, y] == CellState.Empty)
                        candidates.Add(new GridCoord(x, y));
                }
            }
            if (candidates.Count == 0) return new GridCoord(0, 0);
            return candidates[_rng.Next(candidates.Count)];
        }

        private GridCoord ChooseHuntTargetShot()
        {
            // Prefer axis-aligned continuation if >= 2 active hits share a row or column
            if (_activeHits.Count >= 2)
            {
                var axisCandidates = GetAlignedHitExtensions();
                if (axisCandidates.Count > 0)
                    return axisCandidates[_rng.Next(axisCandidates.Count)];
            }

            while (_targetQueue.Count > 0)
            {
                var next = _targetQueue.Dequeue();
                if (IsUnknown(next.x, next.y))
                    return next;
            }

            // Checkerboard hunt for medium AI
            var parity = new List<GridCoord>();
            for (int x = 0; x < BattleshipRules.BoardSize; x++)
            {
                for (int y = 0; y < BattleshipRules.BoardSize; y++)
                {
                    if (_knownBoard[x, y] == CellState.Empty && (x + y) % 2 == 0)
                        parity.Add(new GridCoord(x, y));
                }
            }

            if (parity.Count > 0)
                return parity[_rng.Next(parity.Count)];

            return ChooseRandomShot();
        }

        private List<GridCoord> GetAlignedHitExtensions()
        {
            var result = new List<GridCoord>();
            foreach (var a in _activeHits)
            {
                foreach (var b in _activeHits)
                {
                    if (a.Equals(b)) continue;
                    if (a.x == b.x && Math.Abs(a.y - b.y) == 1)
                    {
                        int minY = Math.Min(a.y, b.y) - 1;
                        int maxY = Math.Max(a.y, b.y) + 1;
                        if (IsUnknown(a.x, minY)) result.Add(new GridCoord(a.x, minY));
                        if (IsUnknown(a.x, maxY)) result.Add(new GridCoord(a.x, maxY));
                    }
                    else if (a.y == b.y && Math.Abs(a.x - b.x) == 1)
                    {
                        int minX = Math.Min(a.x, b.x) - 1;
                        int maxX = Math.Max(a.x, b.x) + 1;
                        if (IsUnknown(minX, a.y)) result.Add(new GridCoord(minX, a.y));
                        if (IsUnknown(maxX, a.y)) result.Add(new GridCoord(maxX, a.y));
                    }
                }
            }
            return result;
        }

        private GridCoord ChooseProbabilityShot()
        {
            int n = BattleshipRules.BoardSize;
            int[,] heat = new int[n, n];
            bool targetMode = _activeHits.Count > 0;

            foreach (var shipType in _remainingEnemyShips)
            {
                int len = BattleshipRules.GetShipLength(shipType);

                // Horizontal placements
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x <= n - len; x++)
                    {
                        EvaluatePlacementWindow(x, y, 1, 0, len, targetMode, heat);
                    }
                }

                // Vertical placements
                for (int x = 0; x < n; x++)
                {
                    for (int y = 0; y <= n - len; y++)
                    {
                        EvaluatePlacementWindow(x, y, 0, 1, len, targetMode, heat);
                    }
                }
            }

            int bestScore = -1;
            var bestCells = new List<GridCoord>();

            for (int x = 0; x < n; x++)
            {
                for (int y = 0; y < n; y++)
                {
                    if (_knownBoard[x, y] != CellState.Empty) continue;
                    int score = heat[x, y];
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCells.Clear();
                        bestCells.Add(new GridCoord(x, y));
                    }
                    else if (score == bestScore)
                    {
                        bestCells.Add(new GridCoord(x, y));
                    }
                }
            }

            if (bestCells.Count > 0)
                return bestCells[_rng.Next(bestCells.Count)];

            return ChooseRandomShot();
        }

        private void EvaluatePlacementWindow(int startX, int startY, int dx, int dy, int len, bool targetMode, int[,] heat)
        {
            int hitOverlap = 0;
            for (int i = 0; i < len; i++)
            {
                int cx = startX + dx * i;
                int cy = startY + dy * i;
                var state = _knownBoard[cx, cy];
                if (state == CellState.Miss || state == CellState.Sunk)
                    return; // Blocked
                if (state == CellState.Hit)
                    hitOverlap++;
            }

            if (targetMode && hitOverlap == 0)
                return;

            int weight = targetMode ? (10 + hitOverlap * 35) : 1;
            for (int i = 0; i < len; i++)
            {
                int cx = startX + dx * i;
                int cy = startY + dy * i;
                if (_knownBoard[cx, cy] == CellState.Empty)
                {
                    heat[cx, cy] += weight;
                }
            }
        }
    }
}
