
using Glober.Shared;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;

namespace Glober.App;

internal class FlagStore
{
    private readonly Dictionary<string, Texture2D> _large = new();
    private readonly Dictionary<string, Texture2D> _small = new();

    public FlagStore(GraphicsDevice graphicsDevice, List<Country> countries)
    {
        foreach (Country c in countries)
        {
            _small[c.Id] = Texture2D.FromFile(graphicsDevice, Path.Combine(AppContext.BaseDirectory, "Data", "Flags", "Small", $"{c.Id}.png"));
            _large[c.Id] = Texture2D.FromFile(graphicsDevice, Path.Combine(AppContext.BaseDirectory, "Data", "Flags", "Large", $"{c.Id}.png"));
        }
    }

    public Texture2D GetLargeFlag(string countryId)
    {
        return _large[countryId];
    }

    public Texture2D GetSmallFlag(string countryId)
    {
        return _small[countryId];
    }
}
