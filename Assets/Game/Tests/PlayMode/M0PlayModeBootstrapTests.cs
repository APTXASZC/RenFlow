#if UNITY_INCLUDE_TESTS
using System.Collections;
using Nindoryu.Presentation.Bootstrap;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Nindoryu.Tests.PlayMode
{
    public sealed class M0PlayModeBootstrapTests
    {
        [UnityTest]
        public IEnumerator GameBootstrap_InitializesSession_AndAdvancesWorld()
        {
            GameObject go = new GameObject("BootstrapTestHost");
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            yield return null;

            Assert.IsNotNull(bootstrap.Session);
            Assert.IsNotNull(bootstrap.Session.ActiveWorld);
            long dayBefore = bootstrap.Session.ActiveWorld.CurrentDay;

            bootstrap.Session.AdvanceDays(5);
            Assert.AreEqual(dayBefore + 5, bootstrap.Session.ActiveWorld.CurrentDay);

            Object.Destroy(go);
        }
    }
}
#endif
