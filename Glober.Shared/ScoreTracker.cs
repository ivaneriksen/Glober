
namespace Glober.Shared;

public class ScoreTracker
{
    public int Correct { get; private set; }
    public int Answered { get; private set; }

    public ScoreTracker()
    {
        Correct = 0;
        Answered = 0;
    }
    public void Record(bool isCorrect)
    {
        if (isCorrect)
        {
            Correct++;
        }
        Answered++;
    }
}
