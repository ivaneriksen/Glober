using Glober.Shared;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Glober.App;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch = null!;
    private SpriteFont _font = null!;
    private SpriteFont _fontBold = null!;
    private int _screenWidth;
    private int _screenHeight;
    private List<Country> _countries = null!;
    private Dictionary<string, CountryShape> _shapes = null!;
    private QuestionGenerator _questionGenerator = null!;
    private Question _currentQuestion = null!;
    private Country? _lastCorrectCountry = null;
    private Color _lastAnswerColor = Color.Green;
    private FlagStore _flags = null!;
    private ScoreTracker _scoreTracker = new();
    private MapRenderer _map = null!;
    private Point _clickPosition;
    private int _clickTolerance = 5;
    private float _zoomAmount = 1.4f;
    private bool _isDragging = false;

    private KeyboardState _previousKeyboardState;
    private MouseState _previousMouseState;
    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef,
            PreferMultiSampling = true
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        _graphics.PreferredBackBufferWidth = 1600;
        _graphics.PreferredBackBufferHeight = 900;
        _graphics.ApplyChanges();

        _screenWidth = _graphics.PreferredBackBufferWidth;
        _screenHeight = _graphics.PreferredBackBufferHeight;

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Font");
        _fontBold = Content.Load<SpriteFont>("FontBold");

        string countriesFolder = Path.Combine(AppContext.BaseDirectory, "Data", "Countries");
        _countries = CountryLoader.LoadAll(countriesFolder);
        string shapesFolder = Path.Combine(AppContext.BaseDirectory, "Data", "Shapes");
        _shapes = ShapeLoader.LoadAll(shapesFolder);

        _map = new MapRenderer(GraphicsDevice, _shapes);

        _questionGenerator = new QuestionGenerator(_countries.Where(c => c.FlagOf is null).ToList(), new Random());
        _currentQuestion = _questionGenerator.Next();

        // Visual check: Print the loaded countries to window
        Window.Title = $"Loaded {_countries.Count} countries and {_shapes.Count} shapes";

        _flags = new FlagStore(GraphicsDevice, _countries);
    }

    protected override void Update(GameTime gameTime)
    {
        //
        // Mouse handling
        //
        MouseState mouseState = Mouse.GetState();
        Rectangle mapArea = GetMapArea();

        // Button state changes between the previous frame and this one
        bool justPressed = mouseState.LeftButton == ButtonState.Pressed &&
                           _previousMouseState.LeftButton == ButtonState.Released;
        bool justReleased = mouseState.LeftButton == ButtonState.Released &&
                            _previousMouseState.LeftButton == ButtonState.Pressed;

        // Positive when scrolling up, negative when scrolling down, 0 when not scrolling
        int scrollDelta = mouseState.ScrollWheelValue - _previousMouseState.ScrollWheelValue;

        
        // A drag only starts when the button is pressed inside the map area,
        // but continues even if the mouse leaves the map afterwards
        if (justPressed && mapArea.Contains(mouseState.Position))
        {
            _isDragging = true;
            
        }
        else if (justReleased)
        {
            _isDragging = false;
        }

        if (justPressed)
        {
            _clickPosition = mouseState.Position;
            for (int i = 0; i < _currentQuestion.Options.Count; i++)
            {
                if (GetOptionBounds(i).Contains(mouseState.Position))
                {
                    Answer(i);
                    break;
                }
            }
        }
        if (justReleased && mapArea.Contains(mouseState.Position) && 
            Vector2.Distance(_clickPosition.ToVector2(), mouseState.Position.ToVector2()) < _clickTolerance)
        {
            string? countryId = _map.FindCountryAt(_map.ScreenToWorld(mouseState.Position, mapArea));
            Window.Title = _countries.Find(c => c.Id == countryId)?.Name ?? "Ocean";
        }
        // Zoom toward the mouse pointer, only while the mouse is over the map
        if (mapArea.Contains(mouseState.Position))
        {
            if (scrollDelta > 0) _map.Zoom(mouseState.Position, mapArea, _zoomAmount);
            else if (scrollDelta < 0) _map.Zoom(mouseState.Position, mapArea, 1 / _zoomAmount);
        }

        // Pan: left button held down in both this frame and the last.
        // The extra check avoids a jump on the first frame of a drag, where the
        // previous mouse position is from before the button was pressed.
        if (_isDragging && mouseState.LeftButton == ButtonState.Pressed && _previousMouseState.LeftButton == ButtonState.Pressed)
        {
            Point delta = mouseState.Position - _previousMouseState.Position;
            _map.PanByPixels(delta.X, delta.Y, mapArea.Width);
        }

        //
        // Keyboard handling
        //
        KeyboardState keyboardState = Keyboard.GetState();
        if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed || keyboardState.IsKeyDown(Keys.Escape))
            Exit();

        for (int i = 0; i < _currentQuestion.Options.Count; i++)
        {
            if (IsNewKeyPress(keyboardState, Keys.D1 + i))
            {
                Answer(i);
                break;
            }
        }

        _previousMouseState = mouseState;
        _previousKeyboardState = keyboardState;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Beige);
        // Remember the full-window viewport, so it can be restored afterwards
        Viewport fullViewport = GraphicsDevice.Viewport;

        GraphicsDevice.Viewport = new Viewport(GetMapArea());
        _map.Draw(GraphicsDevice);

        // Back to the full window for the quiz text and flag
        GraphicsDevice.Viewport = fullViewport;

        // Draw
        _spriteBatch.Begin();
        // Draw the current question
        _spriteBatch.DrawString(_font, $"Which country is this?", new Vector2(100, 50), Color.Black);
        _spriteBatch.Draw(_flags.GetLargeFlag(_currentQuestion.CorrectCountry.Id), new Vector2(100, 100), Color.White);
        // Draw the options
        for (int i = 0; i < _currentQuestion.Options.Count; i++)
        {
            var option = _currentQuestion.Options[i];
            Rectangle optionBounds = GetOptionBounds(i);
            _spriteBatch.DrawString(_font, $"{i + 1}. {option.Name}", new Vector2(optionBounds.X, optionBounds.Y), Color.Black);
        }
        // Draw the last correct answer
        if (_lastCorrectCountry is not null)
        {
            string lastAnswerText = "Last Correct Answer: ";
            _spriteBatch.DrawString(_font, lastAnswerText, new Vector2(50, 20), Color.Black);
            int stringLength = (int)_font.MeasureString(lastAnswerText).X;
            _spriteBatch.DrawString(_fontBold, $"{_lastCorrectCountry.Name} in {GetContinentsString(_lastCorrectCountry)}.", new Vector2(50 + stringLength, 20), _lastAnswerColor);
        }
        // Draw the score
        string scoreText = $"Score: {_scoreTracker.Correct}/{_scoreTracker.Answered}";
        int scoreStringLength = (int)_font.MeasureString(scoreText).X;
        _spriteBatch.DrawString(_font, scoreText, new Vector2(_screenWidth - scoreStringLength - 20, 20), Color.Black);


        _spriteBatch.End();
        base.Draw(gameTime);
    }
    
    // The map's area on screen. Used by Draw (viewport) and Update (panning),
    // so both always agree.
    private Rectangle GetMapArea()
    {
        int mapHeight = Math.Min(_screenHeight / 2, _screenWidth / 2);
        int mapWidth = mapHeight * 2;
        return new Rectangle((_screenWidth - mapWidth) / 2, _screenHeight - mapHeight, mapWidth, mapHeight);
    }
    private string GetContinentsString(Country country)
    {
        string continents = country.Continents[0].ToDisplayName();
        if (country.Continents.Count > 1)
        {
            continents += " (";
            string sep = "";
            for (int i = 1; i < country.Continents.Count; i++)
            {
                continents += sep + country.Continents[i].ToDisplayName();
                sep = ", ";
            }
            continents += ")";
        }
        return continents;
    }
    private Rectangle GetOptionBounds(int index)
    {
        int x = _screenWidth / 2;  // options start at the horizontal center of the window
        int y = 120 + index * 50;
        string optionText = $"{index + 1}. {_currentQuestion.Options[index].Name}";
        Vector2 textSize = _font.MeasureString(optionText);
        return new Rectangle(x, y, (int)textSize.X, (int)textSize.Y);
    }
    private void Answer(int index)
    {
        bool isCorrect = _currentQuestion.Options[index] == _currentQuestion.CorrectCountry;
        _lastAnswerColor = isCorrect ? Color.Green : Color.Red;
        _lastCorrectCountry = _currentQuestion.CorrectCountry;
        _currentQuestion = _questionGenerator.Next();
        _scoreTracker.Record(isCorrect);
    }
    private bool IsNewKeyPress(KeyboardState currentKeyboardState, Keys key)
    {
        return currentKeyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);
    }
}
