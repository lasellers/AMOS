namespace AMOS.WinForms;

internal enum MigrationStrategy
{
    None,
    Inward,
    Outward,
    Aggression,
    Center,
    HelterSkelter,
    OffPath,
    Path,
    Food,
    YourRoutine1,
    YourRoutine2
}

internal struct Cell
{
    public int Tribe;
    public int Resources;
    public int Food;
    public bool Turnover;
    public int Direction;
}

internal sealed class Tribe
{
    public int Population;
    public int MigrationX;
    public int MigrationY;
    public bool DeathEvent;
    public int Direction;
}

internal sealed class Simulation
{
    public const int Width = 170;
    public const int Height = 170;
    public const int NoTribe = 8;
    private const int NoDirection = 8;
    private const int MaxFood = 15;
    private const int MaxResources = 15;
    private const int LowFood = 3;
    private const int StartingFood = 15;
    private const int StartingResources = 15;
    private static readonly (int X, int Y)[] Directions =
    [
        (0, -1), (1, -1), (1, 0), (1, 1),
        (0, 1), (-1, 1), (-1, 0), (-1, -1)
    ];

    private readonly Random random = new();
    private int scanRotation;

    public Cell[,] World { get; } = new Cell[Height, Width];
    public Tribe[] Tribes { get; } = Enumerable.Range(0, NoTribe).Select(_ => new Tribe()).ToArray();
    public int NumberOfTribes { get; set; } = 6;
    public int FoodX { get; private set; }
    public int FoodY { get; private set; }
    public int Generation { get; private set; }
    public int Births { get; private set; }
    public int Deaths { get; private set; }
    public int Fights { get; private set; }
    public int Starvations { get; private set; }
    public int MigrationDecisions { get; private set; }
    public int TotalFood { get; private set; }
    public int TotalResources { get; private set; }
    public int[] MultipleBirths { get; } = new int[3];
    public int Rebellions { get; private set; }
    public int Cities { get; private set; }
    public bool Wraparound { get; set; } = true;
    public MigrationStrategy Migration { get; set; } = MigrationStrategy.Outward;
    public int BirthFood { get; set; } = 7;
    public bool AllowWar { get; set; } = true;
    public bool AllowRebellion { get; set; } = true;
    public bool AllowCities { get; set; } = true;
    public bool AllowCarrying { get; set; } = true;
    public bool AllowWastelands { get; set; } = true;

    public Simulation()
    {
        Reset();
    }

    public void Reset()
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                World[y, x] = new Cell
                {
                    Tribe = NoTribe,
                    Resources = StartingResources,
                    Food = StartingFood,
                    Direction = Migration is MigrationStrategy.OffPath or MigrationStrategy.Path
                        ? random.Next(8)
                        : 0
                };
            }
        }

        for (var tribe = 0; tribe < NumberOfTribes; tribe++)
        {
            Tribes[tribe].Population = 1;
            Tribes[tribe].MigrationX = Width / 2;
            Tribes[tribe].MigrationY = Height / 2;
            Tribes[tribe].DeathEvent = false;
            Tribes[tribe].Direction = 0;
        }

        Generation = 0;
        Births = NumberOfTribes;
        Deaths = 0;
        Fights = 0;
        Starvations = 0;
        MigrationDecisions = 0;
        TotalFood = 0;
        TotalResources = 0;
        Rebellions = 0;
        Cities = 0;
        Array.Clear(MultipleBirths);
        scanRotation = 0;

        for (var tribe = 0; tribe < NumberOfTribes; tribe++)
        {
            var x = random.Next(Width);
            var y = random.Next(Height);
            var cell = World[y, x];
            cell.Tribe = tribe;
            World[y, x] = cell;
        }
    }

    public void Disaster()
    {
        ForEachCell((y, x, cell) =>
        {
            if (cell.Food > 0) cell.Food--;
            if (cell.Resources > 0) cell.Resources--;
            World[y, x] = cell;
        });
    }

    public void Fortune()
    {
        ForEachCell((y, x, cell) =>
        {
            if (cell.Food < MaxFood) cell.Food++;
            if (cell.Resources < MaxResources) cell.Resources++;
            World[y, x] = cell;
        });
    }

    public void SuperFortune()
    {
        ForEachCell((y, x, cell) =>
        {
            cell.Food = MaxFood;
            cell.Resources = MaxResources;
            World[y, x] = cell;
        });
    }

    public void NextGeneration()
    {
        Generation++;
        for (var tribe = 0; tribe < NumberOfTribes; tribe++)
        {
            Tribes[tribe].MigrationX = 0;
            Tribes[tribe].MigrationY = 0;
        }

        TotalFood = 0;
        TotalResources = 0;
        var foods = 0;
        FoodX = 0;
        FoodY = 0;

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var cell = World[y, x];
                cell.Turnover = false;
                TotalFood += cell.Food;
                TotalResources += cell.Resources;

                if (cell.Tribe == NoTribe && cell.Food < cell.Resources && cell.Food < MaxFood)
                    cell.Food++;

                if (cell.Tribe != NoTribe)
                {
                    Tribes[cell.Tribe].MigrationX += x;
                    Tribes[cell.Tribe].MigrationY += y;
                }

                if (cell.Tribe == NoTribe && cell.Food >= BirthFood)
                {
                    FoodX += x;
                    FoodY += y;
                    foods++;
                }

                World[y, x] = cell;
            }
        }

        for (var tribe = 0; tribe < NumberOfTribes; tribe++)
        {
            var population = Tribes[tribe].Population;
            if (population > 0)
            {
                Tribes[tribe].MigrationX /= population;
                Tribes[tribe].MigrationY /= population;
            }
            else
            {
                Tribes[tribe].MigrationX = Width / 2;
                Tribes[tribe].MigrationY = Height / 2;
            }
        }

        if (foods > 0)
        {
            FoodX /= foods;
            FoodY /= foods;
        }

        switch (scanRotation)
        {
            case 0:
                for (var y = 0; y < Height; y++)
                    for (var x = 0; x < Width; x++)
                        NextGenerationCell(y, x);
                break;
            case 1:
                for (var y = 0; y < Height; y++)
                    for (var x = Width - 1; x >= 0; x--)
                        NextGenerationCell(y, x);
                break;
            case 2:
                for (var y = Height - 1; y >= 0; y--)
                    for (var x = 0; x < Width; x++)
                        NextGenerationCell(y, x);
                break;
            case 3:
                for (var y = Height - 1; y >= 0; y--)
                    for (var x = Width - 1; x >= 0; x--)
                        NextGenerationCell(y, x);
                break;
        }

        scanRotation = (scanRotation + 1) & 3;
    }

    public void ClearDeathEvents()
    {
        foreach (var tribe in Tribes)
            tribe.DeathEvent = false;
    }

    private void ForEachCell(Action<int, int, Cell> action)
    {
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                action(y, x, World[y, x]);
    }

    private (int Y, int X) Look(int y, int x, int direction)
    {
        var nextY = y + Directions[direction].Y;
        var nextX = x + Directions[direction].X;
        if (Wraparound)
        {
            nextY = (nextY + Height) % Height;
            nextX = (nextX + Width) % Width;
        }
        else
        {
            nextY = Math.Clamp(nextY, 0, Height - 1);
            nextX = Math.Clamp(nextX, 0, Width - 1);
        }

        return (nextY, nextX);
    }

    private (int Y, int X) LookAt(int y, int x)
    {
        if (Wraparound)
        {
            y = (y + Height) % Height;
            x = (x + Width) % Width;
        }
        else
        {
            y = Math.Clamp(y, 0, Height - 1);
            x = Math.Clamp(x, 0, Width - 1);
        }

        return (y, x);
    }

    private int BestDirectionToMove(int y, int x)
    {
        if (World[y, x].Tribe == NoTribe)
            return NoDirection;

        var direction = Migration == MigrationStrategy.None
            ? DirectionBasedOnLocalConditions(y, x)
            : DirectionToMigrationStrategyPoint(y, x);
        if (direction != NoDirection)
        {
            var cell = World[y, x];
            cell.Direction = direction;
            World[y, x] = cell;
        }

        return direction;
    }

    private int DirectionBasedOnLocalConditions(int y, int x)
    {
        var tribe = World[y, x].Tribe;
        var direction = NoDirection;
        var lastDirection = World[y, x].Direction;
        for (var i = 0; i < 8; i++)
        {
            var (nextY, nextX) = Look(y, x, lastDirection);
            if (World[nextY, nextX].Tribe == NoTribe)
                direction = lastDirection;
            lastDirection = (lastDirection + 1) & 7;
        }

        if (direction == NoDirection)
        {
            lastDirection = World[y, x].Direction;
            for (var i = 0; i < 8; i++)
            {
                var (nextY, nextX) = Look(y, x, lastDirection);
                if (World[nextY, nextX].Tribe != tribe)
                    direction = lastDirection;
                lastDirection = (lastDirection + 1) & 7;
            }
        }

        return direction;
    }

    private int DirectionToMigrationStrategyPoint(int y, int x)
    {
        var tribe = World[y, x].Tribe;
        if (tribe == NoTribe)
            return NoDirection;

        MigrationDecisions++;
        int dx;
        int dy;
        var direction = NoDirection;
        switch (Migration)
        {
            case MigrationStrategy.Outward:
                dy = (int)((double)(y - Tribes[tribe].MigrationY) / (Height / 2.0));
                dx = (int)((double)(x - Tribes[tribe].MigrationX) / (Width / 2.0));
                direction = DirectionForDelta(dx, dy);
                break;
            case MigrationStrategy.Inward:
                dy = -(int)((double)(y - Tribes[tribe].MigrationY) / (Height / 2.0));
                dx = -(int)((double)(x - Tribes[tribe].MigrationX) / (Width / 2.0));
                direction = DirectionForDelta(dx, dy);
                break;
            case MigrationStrategy.Aggression:
            {
                var target = tribe;
                var targetX = Width;
                var targetY = Height;
                for (var other = 0; other < NumberOfTribes; other++)
                {
                    if (Tribes[other].Population <= 0) continue;
                    dx = Math.Abs(Tribes[tribe].MigrationX - Tribes[other].MigrationX);
                    dy = Math.Abs(Tribes[tribe].MigrationY - Tribes[other].MigrationY);
                    if (dx < targetX && dy < targetY)
                    {
                        target = other;
                        targetX = dx;
                        targetY = dy;
                    }
                }

                dy = (int)((double)(y - Tribes[target].MigrationY) / (Height / 2.0));
                dx = (int)((double)(x - Tribes[target].MigrationX) / (Width / 2.0));
                direction = DirectionForDelta(dx, dy);
                break;
            }
            case MigrationStrategy.Center:
            {
                var top = (Height >> 1) - (Height >> 4);
                var bottom = (Height >> 1) + (Height >> 4);
                dy = y < top ? 1 : y > bottom ? -1 : 0;
                var left = (Width >> 1) - (Width >> 4);
                var right = (Width >> 1) + (Width >> 4);
                dx = x < left ? 1 : x > right ? -1 : 0;
                direction = DirectionForDelta(dx, dy);
                break;
            }
            case MigrationStrategy.HelterSkelter:
                direction = Tribes[tribe].Direction++ & 7;
                break;
            case MigrationStrategy.OffPath:
            {
                var cell = World[y, x];
                direction = cell.Direction;
                cell.Direction = (cell.Direction + 1) & 7;
                World[y, x] = cell;
                break;
            }
            case MigrationStrategy.Path:
                direction = World[y, x].Direction;
                break;
            case MigrationStrategy.Food:
                dy = (int)((double)(y - FoodY) / (Height / 2.0));
                dx = (int)((double)(x - FoodX) / (Width / 2.0));
                direction = DirectionForDelta(dx, dy);
                break;
            case MigrationStrategy.YourRoutine1:
                direction = 1;
                break;
            case MigrationStrategy.YourRoutine2:
                direction = 5;
                break;
        }

        if (direction != NoDirection)
        {
            var (nextY, nextX) = Look(y, x, direction);
            if (World[nextY, nextX].Tribe != NoTribe)
                direction = NoDirection;
        }

        return direction;
    }

    private static int DirectionForDelta(int dx, int dy)
    {
        for (var direction = 0; direction < Directions.Length; direction++)
            if (Directions[direction].X == dx && Directions[direction].Y == dy)
                return direction;
        return NoDirection;
    }

    private int BestDirectionToGiveBirth(int y, int x)
    {
        var direction = NoDirection;
        var food = 0;
        var selectedY = y;
        var selectedX = x;
        var lastDirection = World[y, x].Direction;
        for (var i = 0; i < 8; i++)
        {
            var (nextY, nextX) = Look(y, x, lastDirection);
            if (World[nextY, nextX].Tribe == NoTribe && World[nextY, nextX].Food > food)
            {
                direction = lastDirection;
                food = World[nextY, nextX].Food;
                selectedY = nextY;
                selectedX = nextX;
            }

            lastDirection = (lastDirection + 1) & 7;
        }

        if (direction != NoDirection)
        {
            var cell = World[selectedY, selectedX];
            cell.Direction = direction;
            World[selectedY, selectedX] = cell;
        }

        return direction;
    }

    private void MoveIn(int y, int x, int direction)
    {
        var (nextY, nextX) = Look(y, x, direction);
        if (World[nextY, nextX].Tribe != NoTribe) return;

        var source = World[y, x];
        var destination = World[nextY, nextX];
        destination.Tribe = source.Tribe;
        if (AllowCarrying)
        {
            var food = destination.Food + source.Food;
            if (food != 0)
            {
                if (food <= MaxFood)
                {
                    destination.Food = food - 1;
                    source.Food = 1;
                }
                else
                {
                    destination.Food = MaxFood;
                    source.Food = food - MaxFood;
                }
            }
        }

        source.Tribe = NoTribe;
        destination.Turnover = true;
        World[y, x] = source;
        World[nextY, nextX] = destination;
    }

    private void GiveBirth(int y, int x, int direction)
    {
        var (nextY, nextX) = Look(y, x, direction);
        var destination = World[nextY, nextX];
        if (destination.Tribe != NoTribe) return;

        var source = World[y, x];
        var tribe = source.Tribe;
        if (tribe == NoTribe) return;

        Tribes[tribe].Population++;
        destination.Tribe = tribe;
        destination.Turnover = true;
        source.Food -= BirthFood >> 1;
        Births++;
        World[y, x] = source;
        World[nextY, nextX] = destination;
    }

    private void StarveToDeath(int y, int x)
    {
        var cell = World[y, x];
        var tribe = cell.Tribe;
        if (tribe == NoTribe) return;

        Tribes[tribe].Population--;
        cell.Tribe = NoTribe;
        cell.Turnover = true;
        World[y, x] = cell;
        Deaths++;
        Starvations++;
        if (Tribes[tribe].Population == 0)
            Tribes[tribe].DeathEvent = true;
    }

    private int StealFood(int y, int x)
    {
        var food = 0;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var (nextY, nextX) = LookAt(y + dy, x + dx);
                var cell = World[nextY, nextX];
                if (cell.Tribe == NoTribe && cell.Turnover && cell.Food > 0)
                {
                    food += cell.Food;
                    cell.Food--;
                    World[nextY, nextX] = cell;
                }
            }
        }

        return food / 2;
    }

    private void Rebellion(int y, int x)
    {
        if (!AllowRebellion) return;
        var cell = World[y, x];
        var tribe = cell.Tribe;
        if (tribe == NoTribe) return;

        for (var other = 0; other < NumberOfTribes; other++)
        {
            if (other == tribe || Tribes[other].Population <= 0) continue;
            cell.Food += StealFood(y, x);
            cell.Tribe = other;
            Tribes[other].Population++;
            Tribes[tribe].Population--;
            Rebellions++;
            if (Tribes[tribe].Population == 0)
                Tribes[tribe].DeathEvent = true;
            World[y, x] = cell;
            break;
        }
    }

    private bool IsCity(int y, int x)
    {
        var tribe = World[y, x].Tribe;
        var population = 0;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var (nextY, nextX) = LookAt(y + dy, x + dx);
                if (World[nextY, nextX].Tribe == tribe)
                    population++;
            }

        return population >= 7;
    }

    private void CooperativeEffectsOfCity(int y, int x)
    {
        if (!AllowCities) return;
        var cell = World[y, x];
        if (cell.Resources < MaxResources)
            cell.Resources++;
        World[y, x] = cell;
        Cities++;
    }

    private void WarOn(int y, int x, int direction)
    {
        if (!AllowWar) return;
        var (nextY, nextX) = Look(y, x, direction);
        if (World[nextY, nextX].Tribe == NoTribe)
        {
            MoveIn(y, x, direction);
            return;
        }

        var attacker = World[y, x].Tribe;
        var defender = World[nextY, nextX].Tribe;
        if (World[nextY, nextX].Food >= World[y, x].Food && attacker != NoTribe)
        {
            Tribes[attacker].Population--;
            var cell = World[y, x];
            cell.Tribe = NoTribe;
            if (cell.Resources > 0) cell.Resources--;
            World[y, x] = cell;
            if (Tribes[attacker].Population == 0)
                Tribes[attacker].DeathEvent = true;
        }
        else if (defender != NoTribe)
        {
            Tribes[defender].Population--;
            var cell = World[nextY, nextX];
            cell.Tribe = NoTribe;
            if (cell.Resources > 0) cell.Resources--;
            World[nextY, nextX] = cell;
            if (Tribes[defender].Population == 0)
                Tribes[defender].DeathEvent = true;
        }

        var attackerCell = World[y, x];
        var defenderCell = World[nextY, nextX];
        var foodCost = Math.Abs(defenderCell.Food - attackerCell.Food);
        defenderCell.Food = Math.Max(0, defenderCell.Food - foodCost);
        attackerCell.Food = Math.Max(0, attackerCell.Food - foodCost);
        defenderCell.Turnover = true;
        World[y, x] = attackerCell;
        World[nextY, nextX] = defenderCell;
        Deaths++;
        Fights++;
    }

    private void NextGenerationCell(int y, int x)
    {
        var cell = World[y, x];
        if (cell.Turnover || cell.Tribe == NoTribe) return;

        if (cell.Food == 0)
        {
            if (AllowWastelands)
            {
                if (cell.Resources > 0) cell.Resources--;
            }
            else if (cell.Resources > 1)
            {
                cell.Resources--;
            }

            World[y, x] = cell;
            StarveToDeath(y, x);
            cell = World[y, x];
        }
        else
        {
            cell.Food--;
            World[y, x] = cell;
        }

        if (AllowCities && IsCity(y, x))
            CooperativeEffectsOfCity(y, x);

        if (World[y, x].Resources == 0)
            Rebellion(y, x);

        cell = World[y, x];
        if (cell.Food <= LowFood)
        {
            var direction = BestDirectionToMove(y, x);
            if (direction != NoDirection)
            {
                var (nextY, nextX) = Look(y, x, direction);
                if (World[nextY, nextX].Tribe == NoTribe)
                    MoveIn(y, x, direction);
                else if (World[nextY, nextX].Tribe != World[y, x].Tribe)
                    WarOn(y, x, direction);
            }
        }

        var count = 2;
        while (World[y, x].Food >= BirthFood && count > 0)
        {
            var direction = BestDirectionToGiveBirth(y, x);
            if (direction == NoDirection) break;
            GiveBirth(y, x, direction);
            count--;
        }

        if (count != 2)
            MultipleBirths[2 - count]++;

        cell = World[y, x];
        cell.Turnover = true;
        World[y, x] = cell;
    }
}
