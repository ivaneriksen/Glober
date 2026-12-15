using Glober.Shared;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.IO;

namespace Glober.App;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;

    private List<Country> _countries;

    private FlagStore _flags;
    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        // TODO: Add your initialization logic here

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        string countriesFolder = Path.Combine(AppContext.BaseDirectory, "Data", "Countries");
        _countries = CountryLoader.LoadAll(countriesFolder);

        // Visual check: Print the loaded countries to window
        Window.Title = $"Loaded {_countries.Count} countries";

        _flags = new FlagStore(GraphicsDevice, _countries);
    }

    protected override void Update(GameTime gameTime)
    {
        if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || Keyboard.GetState().IsKeyDown(Keys.Escape))
            Exit();

        // TODO: Add your update logic here

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.CornflowerBlue);

        // Draw the test flag
        _spriteBatch.Begin();
        _spriteBatch.Draw(_flags.GetLargeFlag("dk"), new Vector2(100, 100), Color.White);
        _spriteBatch.Draw(_flags.GetSmallFlag("dk"), new Vector2(400, 400), Color.White);
        _spriteBatch.End();

        base.Draw(gameTime);
    }
}
