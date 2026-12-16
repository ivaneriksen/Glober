
namespace Glober.Shared;

public class QuestionGenerator
{
    private readonly List<Country> _countries;
    private readonly Random _rng;
    public QuestionGenerator(List<Country> countries, Random rng)
    {
        if (countries.Count < 4)
        {
            throw new ArgumentException("At least 4 countries are required to generate a question.");
        }
        _countries = countries;
        _rng = rng;
    }

    public Question Next()
    {
        List<Country> options = new();
        options.Add(_countries[_rng.Next(_countries.Count)]);
        for (int i = 0; i < 3; i++)
        {
            Country option;
            do
            {
                option = _countries[_rng.Next(_countries.Count)];
            } while (options.Contains(option));
            options.Add(option);
        }
        return new Question
        {
            CorrectCountry = options[_rng.Next(options.Count)],
            Options = options
        };

    }
}
