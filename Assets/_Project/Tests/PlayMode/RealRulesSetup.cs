#if UNITY_EDITOR
using NUnit.Framework;
using SevenDays.Presentation;

namespace SevenDays.Tests.PlayMode
{
    /// <summary>Test chơi theo luật thật: không dùng chế độ thử "luôn đủ vật liệu".</summary>
    [SetUpFixture]
    public sealed class RealRulesSetup
    {
        [OneTimeSetUp] public void Off() => DevCheats.SuppressFreeMaterials = true;
        [OneTimeTearDown] public void Restore() => DevCheats.SuppressFreeMaterials = false;
    }
}
#endif
