using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace PacManWinForms;

public enum Direction
{
    None,
    Up,
    Down,
    Left,
    Right
}

public enum GameState
{
    Menu,
    Playing,
    Paused,
    GameOver,
    Victory
}

public enum Difficulty
{
    Easy,
    Normal,
    Hard,
    Nightmare
}

public sealed class HighScoreItem
{
    public string Name { get; init; } = "PLAYER";
    public int Score { get; init; }
}

public sealed class Pacman
{
    public Point Cell;
    public Direction Direction = Direction.Left;
    public Direction RequestedDirection = Direction.Left;

    public float X;
    public float Y;
}

public sealed class Ghost
{
    public Point Cell;
    public Point Start;
    public Color Color;

    public Direction Direction = Direction.Left;
    public float X;
    public float Y;

    public Point Target;
    public int TargetTicks;
    public Direction PreviousDirection = Direction.Left;
}

public sealed class Bonus
{
    public Point Cell;
    public bool Active;
}

public sealed class Game
{
    private static readonly string ScoresFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacManWinForms", "highscores.txt");

    public static readonly List<HighScoreItem> HighScores = new();

    public static void LoadHighScores()
    {
        HighScores.Clear();

        try
        {
            if (File.Exists(ScoresFilePath))
            {
                foreach (string line in File.ReadAllLines(ScoresFilePath))
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 2 || !int.TryParse(parts[1], out int score))
                        continue;

                    string name = parts[0].Trim();
                    if (name.Length == 0) name = "PLAYER";
                    if (name.Length > 16) name = name[..16];
                    HighScores.Add(new HighScoreItem { Name = name, Score = Math.Max(0, score) });
                }
            }
        }
        catch
        {
        }

        if (HighScores.Count == 0)
        {
            HighScores.Add(new HighScoreItem { Name = "AAA", Score = 5000 });
            HighScores.Add(new HighScoreItem { Name = "PAC", Score = 3000 });
            HighScores.Add(new HighScoreItem { Name = "WIN", Score = 1500 });
            SaveHighScores();
        }

        SortAndTrim();
    }

    public static void SaveHighScores()
    {
        try
        {
            string? directory = Path.GetDirectoryName(ScoresFilePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string temp = ScoresFilePath + ".tmp";
            File.WriteAllLines(temp, HighScores.Select(x =>
                $"{x.Name.Replace("|", " ")}|{Math.Max(0, x.Score)}"));
            File.Copy(temp, ScoresFilePath, true);
            File.Delete(temp);
        }
        catch
        {
        }
    }

    public static bool AddHighScore(string name, int score)
    {
        name = string.IsNullOrWhiteSpace(name) ? "PLAYER" : name.Trim();
        name = name.Replace("|", " ");
        if (name.Length > 16) name = name[..16];

        HighScores.Add(new HighScoreItem { Name = name, Score = Math.Max(0, score) });
        SortAndTrim();
        SaveHighScores();
        return HighScores.Any(x => x.Name == name && x.Score == Math.Max(0, score));
    }

    public static bool QualifiesForHighScore(int score)
    {
        return HighScores.Count < 10 || score > HighScores.Min(x => x.Score);
    }

    private static void SortAndTrim()
    {
        HighScores.Sort((a, b) => b.Score.CompareTo(a.Score));
        if (HighScores.Count > 10)
            HighScores.RemoveRange(10, HighScores.Count - 10);
    }

    private readonly Random _random = new();
    private bool _victoryScoreSaved;
    private int[,] _map = new int[1, 1];
    private int _foodLeft;
    private int _scaredTicks;
    private int _bonusRespawnTicks;

    public Pacman Pacman { get; } = new();
    public List<Ghost> Ghosts { get; } = new();
    public Bonus Bonus { get; } = new();

    public int Width => _map.GetLength(1);
    public int Height => _map.GetLength(0);

    public int Score { get; private set; }
    public int Lives { get; private set; } = 3;
    public int Level { get; private set; } = 1;
    public Difficulty Difficulty { get; private set; } = Difficulty.Normal;
    public GameState State { get; private set; } = GameState.Menu;

    public bool GhostsScared => _scaredTicks > 0;

    public string DifficultyName => Difficulty switch
    {
        Difficulty.Easy => "EASY",
        Difficulty.Hard => "HARD",
        Difficulty.Nightmare => "NIGHTMARE",
        _ => "NORMAL"
    };

    private float PacmanSpeed => Difficulty switch
    {
        Difficulty.Easy => 0.100f,       
        Difficulty.Normal => 0.115f,     
        Difficulty.Hard => 0.130f,       
        Difficulty.Nightmare => 0.145f,  
        _ => 0.115f
    };

    private float GhostSpeed => Difficulty switch
    {
        Difficulty.Easy => 0.078f,
        Difficulty.Normal => 0.092f,
        Difficulty.Hard => 0.108f,
        Difficulty.Nightmare => 0.125f,
        _ => 0.092f
    };

    private int ScaredDuration => Difficulty switch
    {
        Difficulty.Easy => 480,
        Difficulty.Normal => 330,
        Difficulty.Hard => 250,
        Difficulty.Nightmare => 180,
        _ => 330
    };

    private static readonly Direction[] AllDirections =
    {
        Direction.Up, Direction.Down, Direction.Left, Direction.Right
    };

    public Game()
    {
        LoadHighScores();
        BuildLevel(1);
    }

    public int GetCell(int x, int y) => _map[y, x];

    public void SetDifficulty(Difficulty difficulty) => Difficulty = difficulty;

    public void StartGame(int level)
    {
        Level = Math.Max(1, level);
        Score = 0;
        Lives = StartingLives;
        _victoryScoreSaved = false;
        BuildLevel(Level);
        State = GameState.Playing;
    }

    public void PauseGame()
    {
        if (State == GameState.Playing)
            State = GameState.Paused;
        else if (State == GameState.Paused)
            State = GameState.Playing;
    }

    public void StartNextLevel()
    {
        if (State != GameState.Victory)
            return;

        Level++;
        _victoryScoreSaved = false;
        BuildLevel(Level);
        State = GameState.Playing;
    }

    public void ReturnToMenu()
    {
        State = GameState.Menu;
    }

    public void SetPacmanDirection(Direction direction)
    {
        if (State != GameState.Playing || direction == Direction.None)
            return;

        Pacman.RequestedDirection = direction;

        // Если мы уже в центре клетки, поворачиваем сразу.
        if (IsAtCenter(Pacman.X, Pacman.Y, Pacman.Cell))
        {
            if (!IsWall(Step(Pacman.Cell, direction)))
                Pacman.Direction = direction;
            else if (IsWall(Step(Pacman.Cell, Pacman.Direction)))
                Pacman.Direction = Direction.None;
        }
    }

    public void Update()
    {
        if (State != GameState.Playing)
            return;

        if (_scaredTicks > 0)
            _scaredTicks--;

        if (_bonusRespawnTicks > 0)
            _bonusRespawnTicks--;

        if (!Bonus.Active && _bonusRespawnTicks <= 0 && _random.Next(1000) < 4)
            Bonus.Active = true;

        MovePacmanSmooth();

        if (State == GameState.Playing && HasCollectedAllFood())
        {
            Score += 500;
            SaveVictoryScoreOnce();
            State = GameState.Victory;
            return; 
        }

        MoveGhostsSmooth();
        CheckCollisions();

        if (State == GameState.Playing && HasCollectedAllFood())
        {
            Score += 500;
            SaveVictoryScoreOnce();
            State = GameState.Victory;
        }
    }

    private void SaveVictoryScoreOnce()
    {
        if (_victoryScoreSaved)
            return;

        _victoryScoreSaved = true;

        AddHighScore("PLAYER", Score);
    }

    private bool HasCollectedAllFood()
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            if (_map[y, x] == 2)
                return false;
        }

        return true;
    }

    private void MovePacmanSmooth()
    {
        if (IsAtCenter(Pacman.X, Pacman.Y, Pacman.Cell))
        {
            SnapPacmanToCell();

            if (!IsWall(Step(Pacman.Cell, Pacman.RequestedDirection)))
                Pacman.Direction = Pacman.RequestedDirection;

            if (IsWall(Step(Pacman.Cell, Pacman.Direction)))
                Pacman.Direction = Direction.None;

            EatCurrentCell();
        }

        if (Pacman.Direction == Direction.None)
            return;

        Point next = Step(Pacman.Cell, Pacman.Direction);
        if (IsWall(next))
        {
            Pacman.Direction = Direction.None;
            SnapPacmanToCell();
            return;
        }

        MoveExactlyTowardCenter(ref Pacman.X, ref Pacman.Y, next, PacmanSpeed);

        if (IsAtCenter(Pacman.X, Pacman.Y, next))
        {
            Pacman.Cell = next;
            SnapPacmanToCell();
            EatCurrentCell();
        }
    }

    private void EatCurrentCell()
    {
        int cellValue = _map[Pacman.Cell.Y, Pacman.Cell.X];
        if (cellValue == 2)
        {
            _map[Pacman.Cell.Y, Pacman.Cell.X] = 0;
            _foodLeft--;
            Score += 10;
        }
        else if (cellValue == 3)
        {
            _map[Pacman.Cell.Y, Pacman.Cell.X] = 0;
            _foodLeft--;
            Score += 50;
            _scaredTicks = ScaredDuration;
        }

        if (Bonus.Active && Pacman.Cell == Bonus.Cell)
        {
            Bonus.Active = false;
            _bonusRespawnTicks = 600;
            _scaredTicks = ScaredDuration;
            Score += 50;
        }
    }

    private void MoveGhostsSmooth()
    {
        for (int i = 0; i < Ghosts.Count; i++)
        {
            Ghost ghost = Ghosts[i];

            if (IsAtCenter(ghost.X, ghost.Y, ghost.Cell))
            {
                SnapGhostToCell(ghost);

                List<Direction> options = GetDirections(ghost.Cell);
                if (options.Count == 0)
                {
                    ghost.Direction = Opposite(ghost.Direction);
                    continue;
                }

                Direction selected;
                if (GhostsScared)
                    selected = FarthestFromPacman(options, ghost.Cell);
                else if (i == 0)
                    selected = ChaseByBfs(options, ghost.Cell, Pacman.Cell);
                else if (i == 1)
                    selected = RandomRoute(options, ghost);
                else
                    selected = RoamingTargetRoute(options, ghost);

                ghost.PreviousDirection = ghost.Direction;
                ghost.Direction = selected;
            }

            if (ghost.Direction == Direction.None)
                continue;

            Point next = Step(ghost.Cell, ghost.Direction);
            if (IsWall(next))
            {
                ghost.Direction = Direction.None;
                SnapGhostToCell(ghost);
                continue;
            }

            MoveExactlyTowardCenter(ref ghost.X, ref ghost.Y, next, GhostSpeed);

            if (IsAtCenter(ghost.X, ghost.Y, next))
            {
                ghost.Cell = next;
                SnapGhostToCell(ghost);
            }
        }
    }

    private Direction ChaseByBfs(List<Direction> options, Point start, Point target)
    {
        Direction? best = null;
        int bestDistance = int.MaxValue;

        foreach (Direction first in OrderOptions(options, start, target))
        {
            Point firstCell = Step(start, first);
            int distance = ShortestPathDistance(firstCell, target);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = first;
            }
        }

        if (options.Count > 1 && _random.Next(100) < 5)
            return options[_random.Next(options.Count)];

        return best ?? options[_random.Next(options.Count)];
    }

    private IEnumerable<Direction> OrderOptions(List<Direction> options, Point start, Point target)
    {
        var scored = new List<(Direction dir, int score)>();
        foreach (Direction d in options)
        {
            Point p = Step(start, d);
            int dx = Math.Abs(p.X - target.X);
            int dy = Math.Abs(p.Y - target.Y);
            scored.Add((d, dx + dy));
        }

        scored.Sort((a, b) => a.score.CompareTo(b.score));
        foreach (var item in scored)
            yield return item.dir;
    }

    private Direction RandomRoute(List<Direction> options, Ghost ghost)
    {
        if (options.Count == 1)
            return options[0];

        Direction reverse = Opposite(ghost.Direction);
        var candidates = new List<Direction>(options);

        if (candidates.Count > 1)
            candidates.Remove(reverse);

        if (candidates.Count == 0)
            candidates = options;

        if (candidates.Contains(ghost.Direction) && _random.Next(100) < 40)
            return ghost.Direction;

        return candidates[_random.Next(candidates.Count)];
    }

    private Direction RoamingTargetRoute(List<Direction> options, Ghost ghost)
    {
        if (ghost.TargetTicks <= 0 || IsWall(ghost.Target))
        {
            ghost.Target = RandomReachableTarget();
            ghost.TargetTicks = _random.Next(90, 220);
        }
        else
        {
            ghost.TargetTicks--;
        }

        Direction? best = null;
        int bestDistance = int.MaxValue;

        foreach (Direction d in options)
        {
            int distance = ShortestPathDistance(Step(ghost.Cell, d), ghost.Target);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = d;
            }
        }

        return best ?? RandomRoute(options, ghost);
    }

    private Point RandomReachableTarget()
    {
        for (int i = 0; i < 100; i++)
        {
            int x = _random.Next(1, Width - 1);
            int y = _random.Next(1, Height - 1);
            if (!IsWall(new Point(x, y)))
                return new Point(x, y);
        }

        return Pacman.Cell;
    }

    private int ShortestPathDistance(Point start, Point target)
    {
        if (IsWall(start) || IsWall(target))
            return 9999;

        if (start == target)
            return 0;

        var queue = new Queue<Point>();
        var distances = new Dictionary<Point, int>();
        queue.Enqueue(start);
        distances[start] = 0;

        while (queue.Count > 0)
        {
            Point p = queue.Dequeue();
            int d = distances[p];

            foreach (Direction dir in AllDirections)
            {
                Point n = Step(p, dir);

                if (n.X < 0 || n.Y < 0 || n.X >= Width || n.Y >= Height ||
                    IsWall(n) || distances.ContainsKey(n))
                    continue;

                if (n == target)
                    return d + 1;

                distances[n] = d + 1;
                queue.Enqueue(n);
            }
        }

        return 9999;
    }

    private List<Direction> GetDirections(Point cell)
    {
        var result = new List<Direction>();
        foreach (Direction direction in AllDirections)
        {
            if (!IsWall(Step(cell, direction)))
                result.Add(direction);
        }
        return result;
    }

    private Direction FarthestFromPacman(List<Direction> options, Point ghost)
    {
        Direction best = options[0];
        int bestDistance = -1;

        foreach (Direction direction in options)
        {
            int distance = ShortestPathDistance(Step(ghost, direction), Pacman.Cell);
            if (distance > bestDistance)
            {
                bestDistance = distance;
                best = direction;
            }
        }

        return best;
    }

    private void CheckCollisions()
    {
        foreach (Ghost ghost in Ghosts)
        {
            float dx = ghost.X - Pacman.X;
            float dy = ghost.Y - Pacman.Y;

            if (dx * dx + dy * dy > 0.24f * 0.24f)
                continue;

            if (GhostsScared)
            {
                ghost.X = ghost.Start.X;
                ghost.Y = ghost.Start.Y;
                ghost.Cell = ghost.Start;
                ghost.Direction = Direction.Up;
                ghost.TargetTicks = 0;
                Score += 200;
            }
            else
            {
                Lives--;

                if (Lives <= 0)
                {
                    State = GameState.GameOver;
                    return;
                }

                ResetPositions();
                _scaredTicks = 75;
                return;
            }
        }
    }

    private void ResetPositions()
    {
        SetPacmanPosition(new Point(10, 17), Direction.Left);

        foreach (Ghost ghost in Ghosts)
        {
            ghost.X = ghost.Start.X;
            ghost.Y = ghost.Start.Y;
            ghost.Cell = ghost.Start;
            ghost.Direction = Direction.Up;
            ghost.PreviousDirection = Direction.Up;
            ghost.TargetTicks = 0;
        }
    }

    private void SetPacmanPosition(Point p, Direction direction)
    {
        Pacman.Cell = p;
        Pacman.X = p.X;
        Pacman.Y = p.Y;
        Pacman.Direction = direction;
        Pacman.RequestedDirection = direction;
    }

    private static bool IsAtCenter(float x, float y, Point cell) =>
        Math.Abs(x - cell.X) < 0.0005f && Math.Abs(y - cell.Y) < 0.0005f;

    private static void SnapPacmanToCell(Pacman p)
    {
        p.X = p.Cell.X;
        p.Y = p.Cell.Y;
    }

    private void SnapPacmanToCell() => SnapPacmanToCell(Pacman);

    private static void SnapGhostToCell(Ghost ghost)
    {
        ghost.X = ghost.Cell.X;
        ghost.Y = ghost.Cell.Y;
    }

    private static void MoveExactlyTowardCenter(ref float x, ref float y, Point target, float amount)
    {
        float dx = target.X - x;
        float dy = target.Y - y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);

        if (distance <= amount || distance < 0.00001f)
        {
            x = target.X;
            y = target.Y;
            return;
        }

        float factor = amount / distance;
        x += dx * factor;
        y += dy * factor;
    }

    private Point NearestCell(float x, float y)
    {
        return new Point(
            Math.Clamp((int)MathF.Round(x), 0, Width - 1),
            Math.Clamp((int)MathF.Round(y), 0, Height - 1));
    }

    private void BuildLevel(int level)
    {
        (int width, int height, int extraOpenings) = Difficulty switch
        {
            Difficulty.Easy => (19, 21, 14),
            Difficulty.Normal => (21, 23, 18),
            Difficulty.Hard => (25, 25, 24),
            Difficulty.Nightmare => (29, 27, 34),
            _ => (21, 23, 18)
        };

        _map = GenerateMaze(width, height, extraOpenings);
        _foodLeft = 0;

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            if (_map[y, x] == 0)
            {
                _map[y, x] = 2;
                _foodLeft++;
            }
        }

        SetPowerPellet(1, 1);
        SetPowerPellet(Width - 2, 1);
        SetPowerPellet(1, Height - 2);
        SetPowerPellet(Width - 2, Height - 2);

        int cx = Width / 2;
        int cy = Height / 2;
        CarveArea(cx - 2, cy - 2, cx + 2, cy + 3);

        SetEmpty(cx, cy + 3);
        SetEmpty(cx, cy - 1);
        SetEmpty(cx - 1, cy - 1);
        SetEmpty(cx + 1, cy - 1);
        SetEmpty(cx, cy - 2);

        SetPacmanPosition(new Point(cx, cy + 3), Direction.Left);

        Ghosts.Clear();
        Point[] starts =
        {
            new(cx, cy - 2),
            new(cx - 1, cy - 1),
            new(cx + 1, cy - 1)
        };

        Color[] colors =
        {
            Color.Red,
            Color.HotPink,
            Color.Cyan
        };

        for (int i = 0; i < starts.Length; i++)
        {
            Ghosts.Add(new Ghost
            {
                Cell = starts[i],
                Start = starts[i],
                X = starts[i].X,
                Y = starts[i].Y,
                Color = colors[i],
                Direction = i == 0 ? Direction.Up : (i == 1 ? Direction.Left : Direction.Right),
                PreviousDirection = Direction.Up,
                Target = new Point(-1, -1),
                TargetTicks = 0
            });
        }

        Bonus.Cell = new Point(3, 3);
        Bonus.Active = !IsWall(Bonus.Cell);
        _bonusRespawnTicks = 0;
        _scaredTicks = 0;
    }

    private int[,] GenerateMaze(int width, int height, int extraOpenings)
    {
        var map = new int[height, width];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            map[y, x] = 1;

        var visited = new bool[height, width];
        var stack = new Stack<Point>();
        Point start = new(1, 1);
        visited[start.Y, start.X] = true;
        map[start.Y, start.X] = 0;
        stack.Push(start);

        while (stack.Count > 0)
        {
            Point current = stack.Peek();
            var candidates = new List<Point>();

            foreach (Point d in new[]
            {
                new Point(0, -2), new Point(0, 2),
                new Point(-2, 0), new Point(2, 0)
            })
            {
                int nx = current.X + d.X;
                int ny = current.Y + d.Y;
                if (nx <= 0 || ny <= 0 || nx >= width - 1 || ny >= height - 1)
                    continue;
                if (!visited[ny, nx])
                    candidates.Add(new Point(nx, ny));
            }

            if (candidates.Count == 0)
            {
                stack.Pop();
                continue;
            }

            Point next = candidates[_random.Next(candidates.Count)];
            int mx = (current.X + next.X) / 2;
            int my = (current.Y + next.Y) / 2;
            map[my, mx] = 0;
            map[next.Y, next.X] = 0;
            visited[next.Y, next.X] = true;
            stack.Push(next);
        }

        for (int i = 0; i < extraOpenings; i++)
        {
            int x = 2 + _random.Next(Math.Max(1, width - 4));
            int y = 2 + _random.Next(Math.Max(1, height - 4));
            if ((x & 1) == 1) x--;
            if ((y & 1) == 1) y--;

            if (x <= 0 || y <= 0 || x >= width - 1 || y >= height - 1)
                continue;

            if (map[y, x] == 1 &&
                ((map[y, x - 1] == 0 && map[y, x + 1] == 0) ||
                 (map[y - 1, x] == 0 && map[y + 1, x] == 0)))
                map[y, x] = 0;
        }

        return map;
    }

    private void CarveArea(int left, int top, int right, int bottom)
    {
        left = Math.Max(1, left);
        top = Math.Max(1, top);
        right = Math.Min(Width - 2, right);
        bottom = Math.Min(Height - 2, bottom);

        for (int y = top; y <= bottom; y++)
        for (int x = left; x <= right; x++)
        {
            if (_map[y, x] == 1)
            {
                _map[y, x] = 0;
                _foodLeft++;
            }
        }
    }

    private void SetPowerPellet(int x, int y)
    {
        if (!IsInside(x, y) || _map[y, x] == 1)
            return;

        if (_map[y, x] == 0)
            _foodLeft++;
        _map[y, x] = 3;
    }

    private void SetEmpty(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        if (_map[y, x] == 2 || _map[y, x] == 3)
            _foodLeft--;

        _map[y, x] = 0;
    }

    private bool IsInside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    private bool IsWall(Point p)
    {
        return p.X < 0 ||
               p.Y < 0 ||
               p.X >= Width ||
               p.Y >= Height ||
               _map[p.Y, p.X] == 1;
    }

    private static Point Step(Point p, Direction direction)
    {
        return direction switch
        {
            Direction.Up => new Point(p.X, p.Y - 1),
            Direction.Down => new Point(p.X, p.Y + 1),
            Direction.Left => new Point(p.X - 1, p.Y),
            Direction.Right => new Point(p.X + 1, p.Y),
            _ => p
        };
    }

    private static Direction Opposite(Direction d) => d switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => Direction.None
    };

    private int StartingLives => Difficulty switch
    {
        Difficulty.Easy => 5,
        Difficulty.Hard => 2,
        Difficulty.Nightmare => 1,
        _ => 3
    };
}
