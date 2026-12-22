using System.Collections.Generic;

public class Cloud {
    public int id;
    public int owner;       // who cast it
    public int x, y;        // the center tile
    public float radius;    // tile steps (the same metric as Vision)
    public float timeLeft;  // seconds
}

// The fog clouds of the server world (the Fog ability). Pure C#: the clock comes from outside (Tick).
public class CloudBoard {
    private readonly List<Cloud> clouds = new List<Cloud>();
    private int nextId = 1;

    public IReadOnlyList<Cloud> All { get { return clouds; } }

    public Cloud Add(int owner, int x, int y, float radius, float seconds) {
        var cloud = new Cloud { id = nextId++, owner = owner, x = x, y = y, radius = radius, timeLeft = seconds };
        clouds.Add(cloud);
        return cloud;
    }

    // Moves the time on. The clouds that are over are removed and put into `expired`.
    public void Tick(float dt, List<Cloud> expired) {
        expired.Clear();

        for (int i = clouds.Count - 1; i >= 0; i--) {
            Cloud c = clouds[i];
            c.timeLeft -= dt;

            if (c.timeLeft <= 0f) {
                clouds.RemoveAt(i);
                expired.Add(c);
            }
        }

        expired.Reverse(); // in the order they were cast
    }

    public void Clear() {
        clouds.Clear();
    }
}