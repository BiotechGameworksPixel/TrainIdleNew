using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Editor
{
    /// <summary>
    /// Runs every NUnit [Test] / [TestCase] in TrainIdle.Tests.EditMode (also with [Values]) synchronously, without the Test Runner
    /// window, and writes a report to Temp/TrainIdleTestResults.txt. Handy for automation and quick checks.
    /// Supports [SetUp] / [TearDown]; does not support async or UnityTest coroutines.
    /// </summary>
    public static class HeadlessTestRunner
    {
        public const string ResultPath = "Temp/TrainIdleTestResults.txt";

        [MenuItem("TrainIdle/Tests/Run EditMode Tests (Headless)")]
        public static void RunFromMenu()
        {
            string report = Run(out int pass, out int fail);
            if (fail > 0) Debug.LogError(report);
            else Debug.Log(report);
        }

        public static string Run(out int pass, out int fail) => Run(null, ResultPath, out pass, out fail);

        /// <summary>Runs only the named test classes (null = all), for a quick check of one area.</summary>
        public static string Run(string[] classes, string resultPath, out int pass, out int fail)
        {
            pass = 0;
            fail = 0;
            int skipped = 0;
            StringBuilder failures = new StringBuilder();

            Assembly asm = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "TrainIdle.Tests.EditMode");
            if (asm == null)
            {
                string missing = "[HeadlessTestRunner] TrainIdle.Tests.EditMode assembly not loaded.";
                File.WriteAllText(resultPath, missing);
                return missing;
            }

            foreach (Type type in asm.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsPublic && (classes == null || classes.Contains(t.Name))))
            {
                MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                MethodInfo setup = methods.FirstOrDefault(m => HasAttribute(m, "SetUpAttribute"));
                MethodInfo teardown = methods.FirstOrDefault(m => HasAttribute(m, "TearDownAttribute"));

                foreach (MethodInfo method in methods)
                {
                    var cases = method.GetCustomAttributes(true)
                        .Where(a => a.GetType().Name == "TestCaseAttribute")
                        .Select(a => (object[])a.GetType().GetProperty("Arguments")?.GetValue(a))
                        .ToList();
                    if (HasAttribute(method, "TestAttribute"))
                    {
                        if (method.GetParameters().Length == 0) cases.Add(null);
                        else cases.AddRange(Combinations(method)); // [Values(…)] on its parameters
                    }

                    foreach (object[] args in cases)
                    {
                        string name = $"{type.Name}.{method.Name}" + (args != null ? $"({string.Join(", ", args)})" : "");
                        object instance = Activator.CreateInstance(type);
                        try
                        {
                            setup?.Invoke(instance, null);
                            try { method.Invoke(instance, args); }
                            finally { teardown?.Invoke(instance, null); }
                            pass++;
                        }
                        catch (TargetInvocationException e)
                        {
                            Exception inner = e.InnerException ?? e;
                            if (inner.GetType().Name == "SuccessException") { pass++; continue; }
                            if (inner.Message.Contains("No log scope is available"))
                            {
                                // Uses LogAssert, which only works inside Unity's Test Runner window.
                                skipped++;
                                failures.AppendLine($"SKIP {name}: uses LogAssert (run it in Window > General > Test Runner)");
                                continue;
                            }
                            fail++;
                            string where = (inner.StackTrace ?? "").Split('\n')
                                .FirstOrDefault(l => l.Contains("TrainIdle.Tests"))?.Trim();
                            failures.AppendLine($"FAIL {name}: {inner.GetType().Name}: {inner.Message.Trim()}");
                            if (!string.IsNullOrEmpty(where)) failures.AppendLine($"     {where}");
                        }
                    }
                }
            }

            string report = $"[HeadlessTestRunner] {pass} passed, {fail} failed, {skipped} skipped ({DateTime.Now:HH:mm:ss})\n{failures}";
            File.WriteAllText(resultPath, report);
            return report;
        }

        /// <summary>Every combination of the [Values] given for the parameters.</summary>
        private static System.Collections.Generic.IEnumerable<object[]> Combinations(MethodInfo method)
        {
            var all = new System.Collections.Generic.List<object[]> { new object[0] };
            foreach (ParameterInfo p in method.GetParameters())
            {
                object given = p.GetCustomAttributes(true).FirstOrDefault(a => a.GetType().Name == "ValuesAttribute");
                object[] values = null;
                for (Type t = given?.GetType(); t != null && values == null; t = t.BaseType)
                    values = t.GetField("data", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(given) as object[];
                if (values == null || values.Length == 0) values = new[] { p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null };
                all = all.SelectMany(before => values.Select(v => before.Append(v).ToArray())).ToList();
            }
            return all;
        }

        private static bool HasAttribute(MemberInfo member, string attributeName) =>
            member.GetCustomAttributes(true).Any(a => a.GetType().Name == attributeName);
    }
}
