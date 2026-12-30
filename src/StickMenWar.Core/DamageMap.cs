namespace StickMenWar.Core;

/// <summary>
/// Coarse grid of the battlefield. 0 = intact desktop, 1 = blown open, 2 = built back up.
/// </summary>
public sealed class DamageMap
{
    public float Cell { get; private set; } = 8f;
    public int Cols { get; private set; }
    public int Rows { get; private set; }
    byte[] _cells = Array.Empty<byte>();

    public void Resize(float width, float height, float cell)
    {
        Cell = Math.Max(4f, cell);
        Cols = Math.Max(1, (int)MathF.Ceiling(width / Cell));
        Rows = Math.Max(1, (int)MathF.Ceiling(height / Cell));
        _cells = new byte[Cols * Rows];
    }

    public void Clear()
    {
        Array.Clear(_cells);
    }

    public bool IsHole(float x, float y)
    {
        if (!TryIndex(x, y, out int i)) return false;
        return _cells[i] == 1;
    }

    public void Carve(float x, float y, float radius)
    {
        if (_cells.Length == 0 || radius <= 0) return;
        int c0 = Math.Clamp((int)((x - radius) / Cell), 0, Cols - 1);
        int c1 = Math.Clamp((int)((x + radius) / Cell), 0, Cols - 1);
        int r0 = Math.Clamp((int)((y - radius) / Cell), 0, Rows - 1);
        int r1 = Math.Clamp((int)((y + radius) / Cell), 0, Rows - 1);
        float r2 = radius * radius;
        for (int r = r0; r <= r1; r++)
        {
            for (int c = c0; c <= c1; c++)
            {
                float cx = (c + 0.5f) * Cell;
                float cy = (r + 0.5f) * Cell;
                float dx = cx - x;
                float dy = cy - y;
                if (dx * dx + dy * dy <= r2)
                    _cells[r * Cols + c] = 1;
            }
        }
    }

    public void FillRect(float x, float y, float w, float h)
    {
        if (_cells.Length == 0) return;
        int c0 = Math.Clamp((int)(x / Cell), 0, Cols - 1);
        int c1 = Math.Clamp((int)((x + w) / Cell), 0, Cols - 1);
        int r0 = Math.Clamp((int)(y / Cell), 0, Rows - 1);
        int r1 = Math.Clamp((int)((y + h) / Cell), 0, Rows - 1);
        for (int r = r0; r <= r1; r++)
            for (int c = c0; c <= c1; c++)
                _cells[r * Cols + c] = 2;
    }

    public void Heal(float x, float y, float radius)
    {
        if (_cells.Length == 0) return;
        int c0 = Math.Clamp((int)((x - radius) / Cell), 0, Cols - 1);
        int c1 = Math.Clamp((int)((x + radius) / Cell), 0, Cols - 1);
        int r0 = Math.Clamp((int)((y - radius) / Cell), 0, Rows - 1);
        int r1 = Math.Clamp((int)((y + radius) / Cell), 0, Rows - 1);
        float r2 = radius * radius;
        for (int r = r0; r <= r1; r++)
        {
            for (int c = c0; c <= c1; c++)
            {
                float cx = (c + 0.5f) * Cell;
                float cy = (r + 0.5f) * Cell;
                float dx = cx - x;
                float dy = cy - y;
                if (dx * dx + dy * dy <= r2 && _cells[r * Cols + c] == 1)
                    _cells[r * Cols + c] = 0;
            }
        }
    }

    bool TryIndex(float x, float y, out int index)
    {
        index = 0;
        if (_cells.Length == 0 || x < 0 || y < 0) return false;
        int c = (int)(x / Cell);
        int r = (int)(y / Cell);
        if (c < 0 || r < 0 || c >= Cols || r >= Rows) return false;
        index = r * Cols + c;
        return true;
    }
}
