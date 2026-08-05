using System.Text;

namespace BusStop;

sealed class BusArrivedEventArgs : EventArgs
{
    public int BusIndex;
    public int Boarded;
    public int LeftWaiting;
    public int RouteNumber;
}

sealed class PeopleArrivedEventArgs : EventArgs
{
    public int Added;
    public int TotalWaiting;
}

sealed class Station
{
    private readonly object gate = new();
    private int peopleWaiting;

    public readonly int RouteNumber;
    public readonly int BusCapacity;

    public event EventHandler<PeopleArrivedEventArgs>? PeopleArrived;
    public event EventHandler<BusArrivedEventArgs>? BusArrived;

    public Station(int routeNumber, int busCapacity)
    {
        RouteNumber = routeNumber;
        BusCapacity = busCapacity;
    }

    public void AddPeople(int count)
    {
        int total;
        lock (gate)
        {
            peopleWaiting += count;
            total = peopleWaiting;
        }
        PeopleArrived?.Invoke(this, new PeopleArrivedEventArgs { Added = count, TotalWaiting = total });
    }

    public void ServeBus(int busIndex)
    {
        int boarded, left;
        lock (gate)
        {
            boarded = Math.Min(BusCapacity, peopleWaiting);
            peopleWaiting -= boarded;
            left = peopleWaiting;
        }
        BusArrived?.Invoke(this, new BusArrivedEventArgs
        {
            BusIndex = busIndex,
            Boarded = boarded,
            LeftWaiting = left,
            RouteNumber = RouteNumber
        });
    }

    public int Waiting { get { lock (gate) return peopleWaiting; } }
}

static class Program
{
    const int RouteNumber = 175;
    const int BusCapacity = 40;
    const int BusesPerDay = 15;
    const int PeopleWaves = 30;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var station = new Station(RouteNumber, BusCapacity);
        var rng = new Random();

        long totalArrived = 0;
        long totalBoarded = 0;

        station.PeopleArrived += (_, e) =>
            Console.WriteLine($"[Зупинка] Прийшло {e.Added} осіб. Разом чекає: {e.TotalWaiting}");

        station.BusArrived += (_, e) =>
        {
            Console.WriteLine($"[Автобус №{e.RouteNumber}] Рейс {e.BusIndex}: сів{(e.Boarded == 1 ? "" : "")} " +
                              $"{e.Boarded}/{BusCapacity} пас. Залишилось на зупинці: {e.LeftWaiting}");
        };

        station.BusArrived += (_, e) => Interlocked.Add(ref totalBoarded, e.Boarded);

        var dayOver = new ManualResetEventSlim(false);

        var peopleThread = new Thread(() =>
        {
            for (int w = 0; w < PeopleWaves && !dayOver.IsSet; w++)
            {
                int added = rng.Next(5, 41);
                Interlocked.Add(ref totalArrived, added);
                station.AddPeople(added);
                Thread.Sleep(rng.Next(60, 140));
            }
        })
        { Name = "People" };

        var busThread = new Thread(() =>
        {
            for (int b = 1; b <= BusesPerDay; b++)
            {
                Thread.Sleep(rng.Next(250, 500));
                station.ServeBus(b);
            }
            dayOver.Set();
        })
        { Name = "Buses" };

        Console.WriteLine($"Початок робочого дня. Маршрут №{RouteNumber}, місткість автобуса {BusCapacity}, рейсів {BusesPerDay}.\n");

        peopleThread.Start();
        busThread.Start();

        busThread.Join();
        peopleThread.Join();

        Console.WriteLine($"\nКінець дня.");
        Console.WriteLine($"Усього прийшло людей: {totalArrived}");
        Console.WriteLine($"Усього перевезено: {totalBoarded}");
        Console.WriteLine($"Залишилось на кінцевій: {station.Waiting}");

        dayOver.Dispose();
    }
}
