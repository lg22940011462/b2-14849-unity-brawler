using System.Collections;
using AlleyDock.Core;
using AlleyDock.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlleyDock.Tests
{
    public class GameRootTests
    {
        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Main");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScreensFollowThePublicCallsAndVirtualInputMovesThePlayer()
        {
            yield return Load();
            var game = Object.FindAnyObjectByType<GameRoot>();
            Assert.AreEqual("Title", game.Screen);
            Assert.AreEqual(0, game.Simulation.StepCount);

            game.StartGame();
            Assert.AreEqual("Playing", game.Screen);
            game.SetVirtualInput(Buttons.Right);
            yield return new WaitForSeconds(.5f);
            var moved = game.Simulation.Fighters[0].X;
            Assert.Greater(moved, 1000 + 60 * 20);

            game.TogglePause();
            Assert.AreEqual("Paused", game.Screen);
            var steps = game.Simulation.StepCount;
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(steps, game.Simulation.StepCount);
            game.TogglePause();
            Assert.AreEqual("Playing", game.Screen);

            game.RestartGame();
            Assert.AreEqual((0, 1000), (game.Simulation.StepCount, game.Simulation.Fighters[0].X));
        }

        [UnityTest]
        public IEnumerator DefeatShowsTheResultScreenAndRestartLeavesIt()
        {
            yield return Load();
            var game = Object.FindAnyObjectByType<GameRoot>();
            game.StartGame();
            game.SetVirtualInput(Buttons.None);
            Time.timeScale = 20f;
            var limit = Time.realtimeSinceStartup + 40f;
            while (game.Screen == "Playing" && Time.realtimeSinceStartup < limit) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual("Result", game.Screen);
            Assert.AreEqual(Phase.Defeat, game.Simulation.Phase);
            game.RestartGame();
            Assert.AreEqual("Playing", game.Screen);
            Assert.AreEqual(100, game.Simulation.Fighters[0].Hp);
        }
    }
}
