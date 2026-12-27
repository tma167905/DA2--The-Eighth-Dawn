#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
[InitializeOnLoad]
public class InteractionAuditDriver : ICallbacks
{
    static TestRunnerApi api;
    static InteractionAuditDriver() { api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new InteractionAuditDriver()); }
    [MenuItem("Tools/QA Temp/Edit")] static void Edit(){Run("Edit",new Filter{testMode=TestMode.EditMode,assemblyNames=new[]{"SevenDays.Tests.EditMode"}});}
    [MenuItem("Tools/QA Temp/Play")] static void Play(){Run("Play",new Filter{testMode=TestMode.PlayMode,assemblyNames=new[]{"SevenDays.Tests.PlayMode"}});}
    static void Run(string mode,Filter f){SessionState.SetString("Ry.InteractionQA",mode);api.Execute(new ExecutionSettings(f));}
    public void RunStarted(ITestAdaptor t){} public void TestStarted(ITestAdaptor t){} public void TestFinished(ITestResultAdaptor t){}
    public void RunFinished(ITestResultAdaptor r){var key=SessionState.GetString("Ry.InteractionQA","");if(key=="")return;TestRunnerApi.SaveResultToFile(r,Path.Combine(Application.temporaryCachePath,"Interactions"+key+".xml"));SessionState.EraseString("Ry.InteractionQA");}
}
#endif
