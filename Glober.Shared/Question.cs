
namespace Glober.Shared;

public class Question
{
    public required Country CorrectCountry { get; set; }

    public required List<Country> Options { get; set; }


}
