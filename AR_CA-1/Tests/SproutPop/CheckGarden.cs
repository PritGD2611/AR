// In SproutPop Editor Play Mode, run from the project root:
// unity command script run --file Tests/SproutPop/CheckGarden.cs --entry CheckGarden.Main
using System;
using System.Threading.Tasks;
using UnityEngine;
using SproutPop;
using Phase = SproutPop.SproutPopGame.Phase;

public static class CheckGarden
{
    static SproutPopGame game;
    static int checks;

    static void Check(bool condition, string description)
    {
        if (!condition)
            throw new Exception($"{description} failed in {game.State} at {game.Catches} catches, {game.Score} points.");
        checks++;
    }

    static Vector2 Center(int index) =>
        Camera.main.WorldToScreenPoint(game.critters[index].TransformPoint(0, 2.55f, 0));

    static void Button(string name) => game.Tap(GameObject.Find(name).transform.position);

    static async Task Wait(float seconds = .1f)
    {
        float end = Time.realtimeSinceStartup + seconds;
        do
        {
            await Awaitable.NextFrameAsync();
        } while (Time.realtimeSinceStartup < end);
    }

    public static async Task<string> Main()
    {
        game = UnityEngine.Object.FindFirstObjectByType<SproutPopGame>();
        if (!Application.isEditor || !Application.isPlaying || !game || !game.Practice)
            throw new InvalidOperationException("Run in the SproutPop scene in Editor Play Mode.");

        checks = 0;
        int previous = PlayerPrefs.GetInt(SproutPopGame.RecordKey, -1);
        try
        {
            await ExerciseRound(game.Best);
            return $"{checks} checks passed. Perfect score {game.Score}.";
        }
        finally
        {
            if (previous < 0) PlayerPrefs.DeleteKey(SproutPopGame.RecordKey);
            else PlayerPrefs.SetInt(SproutPopGame.RecordKey, previous);
            PlayerPrefs.Save();
        }
    }

    static async Task ExerciseRound(int startingBest)
    {
        if (game.State == Phase.Playing)
        {
            Button("Options");
            await Wait();
        }
        if (game.State != Phase.Ready)
        {
            Button("Options");
            await Wait();
        }

        Check(game.State == Phase.Ready, "Home");
        Button("Play");
        await Wait();
        Check(game.State == Phase.Playing && game.Seconds < 45 && game.Catches == 0, "Start");
        game.Tap(Vector2.zero);
        Check(game.Catches == 0, "Empty tap");
        game.Tap(Center(game.Target));
        game.Tap(Center(game.Target));
        Check(game.Score == 10 && game.Catches == 1, "Double tap protection");
        await Wait(.45f);
        game.Tap(Center((game.Target + 1) % 3));
        Check(game.Score == 10 && game.Streak == 0 && game.Catches == 1, "Wrong tap");

        Button("Options");
        float seconds = game.Seconds;
        await Wait(.45f);
        Check(game.State == Phase.Paused && game.Seconds == seconds, "Pause");
        game.Tap(Center(game.Target));
        Check(game.Catches == 1, "Paused tap");
        Button("Play");
        await Wait();
        Check(game.State == Phase.Playing && game.Seconds < seconds, "Resume");
        game.SendMessage("OnApplicationPause", true);
        await Wait();
        game.SendMessage("OnApplicationPause", false);
        await Wait();
        Check(game.State == Phase.Paused, "Application pause");
        Button("Options");
        await Wait();
        Button("Play");
        await Wait();

        int score = 0;
        for (int i = 0; i < 12; i++)
        {
            int target = game.Target;
            Vector2 before = Center(target);
            game.Tap(before);
            score += 10 * Math.Min(3, i + 1);
            Check(game.Score == score && game.Catches == i + 1, "Scoring");
            await Wait(.45f);
            if (i == 11) break;

            Check(game.Target != target, "Target swap");
            Check(Vector2.Distance(Center(target), before) > Screen.safeArea.width * .02f, "Hop");
            for (int j = 0; j < 3; j++)
                Check(Vector2.Distance(Center(j), Center((j + 1) % 3)) > 5, "Overlap");
        }
        Check(game.State == Phase.Won && game.Best == 330 &&
              (startingBest == 330 || PlayerPrefs.GetInt(SproutPopGame.RecordKey) == 330), "Win and saved best");
        game.Tap(Center(game.Target));
        Check(game.Catches == 12, "End lock");
    }
}