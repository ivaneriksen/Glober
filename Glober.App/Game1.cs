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
    private SpriteFont _font;

    private List<Country> _countries;
    private QuestionGenerator _questionGenerator;
    private Question _currentQuestion;
    private FlagStore _flags;

    private KeyboardState _previousKeyboardState;
    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        _graphics.PreferredBackBufferWidth = 1280;
        _graphics.PreferredBackBufferHeight = 720;
        _graphics.ApplyChanges();

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Font");

        string countriesFolder = Path.Combine(AppContext.BaseDirectory, "Data", "Countries");
        _countries = CountryLoader.LoadAll(countriesFolder);
        _questionGenerator = new QuestionGenerator(_countries, new Random());
        _currentQuestion = _questionGenerator.Next();

        // Visual check: Print the loaded countries to window
        Window.Title = $"Loaded {_countries.Count} countries";

        _flags = new FlagStore(GraphicsDevice, _countries);
    }

    protected override void Update(GameTime gameTime)
    {
        KeyboardState keyboardState = Keyboard.GetState();
        if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || Keyboard.GetState().IsKeyDown(Keys.Escape))
            Exit();

        if (IsNewKeyPress(keyboardState, Keys.D1))
        {
            Answer(0);
        }
        else if (IsNewKeyPress(keyboardState, Keys.D2))
        {
            Answer(1);
        }
        else if (IsNewKeyPress(keyboardState, Keys.D3))
        {
            Answer(2);
        }
        else if (IsNewKeyPress(keyboardState, Keys.D4))
        {
            Answer(3);
        }

        _previousKeyboardState = keyboardState;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.CornflowerBlue);

        // Draw
        _spriteBatch.Begin();
        // Draw the current question
        _spriteBatch.DrawString(_font, $"Which country is this?", new Vector2(100, 50), Color.Black);
        _spriteBatch.Draw(_flags.GetLargeFlag(_currentQuestion.CorrectCountry.Id), new Vector2(100, 100), Color.White);
        for (int i = 0; i < _currentQuestion.Options.Count; i++)
        {
            var option = _currentQuestion.Options[i];
            _spriteBatch.DrawString(_font, $"{i + 1}. {option.Name}", new Vector2(800, 120 + i * 50), Color.Black);
        }
        _spriteBatch.End();

        base.Draw(gameTime);
    }

    private bool Answer(int index)
    {
        bool isCorrect = _currentQuestion.Options[index] == _currentQuestion.CorrectCountry;
        Window.Title = isCorrect ? "Correct!" : "Incorrect!";
        _currentQuestion = _questionGenerator.Next();
        return isCorrect;
    }
    private bool IsNewKeyPress(KeyboardState currentKeyboardState, Keys key)
    {
        return currentKeyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);
    }
}
