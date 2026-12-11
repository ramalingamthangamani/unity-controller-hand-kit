using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ControllerHandKit.Tests
{
    /// <summary>
    /// The test that keeps the package a package.
    ///
    /// <b>ControllerHandKit claims one thing above all: that the folder can be copied into any Unity
    /// project and work unchanged.</b> That claim is only true while this file passes. An asmdef
    /// enforces it for compiled references, but a convenience <c>using</c> added in a hurry, a
    /// single <c>#if UNITY_EDITOR</c>, or one host type named in passing costs nothing today and is
    /// discovered by whoever imports the package into the NEXT project, as a wall of compile errors
    /// in code they have never read.
    ///
    /// Three checks, because each catches what the others cannot:
    ///
    /// <list type="number">
    /// <item><b>Source.</b> Every <c>.cs</c> under <c>Runtime/</c> is read and searched for the
    /// names it must never speak. This catches a using statement the asmdef would have caught only
    /// if the referenced assembly happened to be absent.</item>
    /// <item><b>Assemblies.</b> The runtime asmdef must reference nothing at all, and the adapter
    /// must be guarded by a define constraint so a project without that SDK skips compiling it
    /// instead of failing to resolve it. ⚠ A define constraint whose symbol nothing ever defines is
    /// WORSE than none: the adapter silently never compiles, the suppressor component cannot be
    /// added to anything, and the controller meshes render over the hands in a project whose
    /// console is empty.</item>
    /// <item><b>Layout.</b> The export walks fixed folders. A file in the wrong one still compiles
    /// here and is simply left behind when the package ships.</item>
    /// </list>
    ///
    /// <b>Comments and string literals are excluded from the source scan, deliberately.</b> The
    /// house style requires summaries that name the trap, and these traps have names — a seam's
    /// summary must be free to say which SDK its adapter wraps without failing the test that exists
    /// to stop it depending on that SDK. What is scanned is code, which is the only thing that can
    /// break the import.
    /// </summary>
    public class ControllerHandKitBoundaryTests
    {
        private static string PackageRoot => ResolvePackageRoot();
        private static string RuntimeFolder => PackageRoot + "/Runtime";

        private static string RuntimeAsmdef => RuntimeFolder + "/ControllerHandKit.asmdef";
        private static string EditorAsmdef => PackageRoot + "/Editor/ControllerHandKit.Editor.asmdef";
        private static string MetaAsmdef =>
            PackageRoot + "/Adapters/Meta/ControllerHandKit.Adapters.Meta.asmdef";
        private static string MetaEditorAsmdef =>
            PackageRoot + "/Adapters/Meta/Editor/ControllerHandKit.Adapters.Meta.Editor.asmdef";
        private static string TestsAsmdef => PackageRoot + "/Tests/ControllerHandKit.Tests.asmdef";

        private static string ResolvePackageRoot()
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("ControllerHandKit t:AssemblyDefinitionAsset"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == "ControllerHandKit")
                    return Path.GetDirectoryName(Path.GetDirectoryName(path))?.Replace('\\', '/');
            }
            return "Assets/ControllerHandKit";
        }

        /// <summary>
        /// What the runtime may never name, and why each one is here.
        ///
        /// The first group is this host project: naming any of it means the package cannot leave.
        /// The second is a framework the next project may not have installed — an XR SDK in
        /// particular, because the entire adapter layer exists so the runtime does not have to know
        /// which one is in use. The last is the editor: a runtime that calls into
        /// <c>UnityEditor</c> compiles perfectly in the editor and fails the player build, which is
        /// the one moment nobody is looking at this folder.
        /// </summary>
        private static readonly string[] Forbidden =
        {
            // This project.
            "VRKneeSurgery",
            "VRSurgery",
            "SpatialUI",
            "MeshCutSystem",
            "GraspKit",

            // Frameworks the next project may not have.
            "Oculus",
            "OVR",
            "Meta.",
            "UnityEngine.XR",
            "UnityEngine.InputSystem",

            // The editor, in every form.
            "UnityEditor",
            "UNITY_EDITOR",
        };

        // ── 1. Source ───────────────────────────────────────────────────────────

        [Test]
        public void The_runtime_names_nothing_from_this_project_and_no_SDK()
        {
            string root = Abs(RuntimeFolder);
            Assert.IsTrue(Directory.Exists(root),
                $"No runtime folder at {RuntimeFolder}. There is nothing to check, and a boundary " +
                "test that passes because it found nothing is worse than no boundary test at all.");

            string[] files = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files,
                $"No C# files under {RuntimeFolder}. Same reason: an empty scan is a false green, " +
                "and this is the check the package's portability claim rests on.");

            var offenders = new List<string>();

            foreach (string file in files)
            {
                string source = File.ReadAllText(file);
                string[] original = source.Split('\n');
                string[] code = BlankCommentsAndLiterals(source).Split('\n');

                for (int i = 0; i < code.Length; i++)
                {
                    foreach (string forbidden in Forbidden)
                    {
                        if (!code[i].Contains(forbidden)) continue;

                        offenders.Add(
                            $"  {ToProjectPath(file)}:{i + 1}  names '{forbidden}'\n" +
                            $"      {original[i].Trim()}");
                        break;
                    }
                }
            }

            Assert.IsEmpty(offenders,
                "The ControllerHandKit runtime has named something outside itself:\n" +
                string.Join("\n", offenders) +
                "\n\nThe whole claim of this package — that the folder drops into another project " +
                "unchanged — is only true while this test passes. Move the coupling into " +
                "Adapters/ and give the runtime an interface to talk through; a one-method " +
                "interface is cheaper than the coupling it prevents. Comments and string literals " +
                "are not scanned, so if this fired on documentation the scan itself is wrong.");
        }

        // ── 2. Assemblies ───────────────────────────────────────────────────────

        [Test]
        public void The_runtime_assembly_references_nothing_at_all()
        {
            Asmdef runtime = Read(RuntimeAsmdef);

            Assert.IsTrue(runtime.references == null || runtime.references.Length == 0,
                "The runtime asmdef references " +
                string.Join(", ", runtime.references ?? new string[0]) +
                ". It must reference nothing: every reference is an assembly that has to exist, by " +
                "that exact name, in every project this package is dropped into. Unity reports a " +
                "missing one as a broken assembly definition and then compiles the package's " +
                "scripts into Assembly-CSharp instead — so the code appears to work while the " +
                "asmdef silently does not, and the boundary stops being enforced by anything.");

            Assert.IsTrue(runtime.autoReferenced,
                "The runtime assembly is not auto-referenced, so a host project's own scripts " +
                "cannot see ControllerHandKit types without adding an explicit reference first.");
        }

        [Test]
        public void The_Meta_adapter_is_skipped_in_a_project_that_has_no_Meta_SDK()
        {
            AssertOptionalDependency(MetaAsmdef,
                package: "com.meta.xr.sdk.interaction", symbol: "CONTROLLERHANDKIT_META");
        }

        [Test]
        public void The_Meta_editor_adapter_is_skipped_in_a_project_that_has_no_Meta_SDK()
        {
            AssertOptionalDependency(MetaEditorAsmdef,
                package: "com.meta.xr.sdk.interaction", symbol: "CONTROLLERHANDKIT_META");
        }

        [Test]
        public void The_editor_assemblies_never_reach_a_player_build()
        {
            foreach (string path in new[] { EditorAsmdef, MetaEditorAsmdef, TestsAsmdef })
            {
                Asmdef asmdef = Read(path);

                AssertContains(asmdef.includePlatforms, "Editor",
                    $"{path} is not restricted to the Editor. It compiles and runs perfectly in " +
                    "the editor either way — the failure arrives at the player build, on somebody " +
                    "else's machine, as unresolved UnityEditor symbols in a package they did not " +
                    "write.");
            }
        }

        // ── 3. Layout ───────────────────────────────────────────────────────────

        [Test]
        public void The_folders_the_export_walks_all_exist()
        {
            foreach (string folder in new[]
                     {
                         PackageRoot,
                         PackageRoot + "/Runtime",
                         PackageRoot + "/Editor",
                         PackageRoot + "/Adapters/Meta",
                         PackageRoot + "/Adapters/Meta/Editor",
                         PackageRoot + "/Tests",
                     })
            {
                Assert.IsTrue(Directory.Exists(Abs(folder)),
                    $"Missing folder {folder}. The export ships fixed paths, so a file filed " +
                    "somewhere else still compiles here and is left behind when the package is " +
                    "copied out — the next project imports a package with a hole in it and the " +
                    "missing part is whichever one nobody happened to test.");
            }
        }

        [Test]
        public void Every_assembly_the_package_ships_is_where_the_package_expects_it()
        {
            var expected = new Dictionary<string, string>
            {
                { RuntimeAsmdef, "ControllerHandKit" },
                { EditorAsmdef, "ControllerHandKit.Editor" },
                { MetaAsmdef, "ControllerHandKit.Adapters.Meta" },
                { MetaEditorAsmdef, "ControllerHandKit.Adapters.Meta.Editor" },
                { TestsAsmdef, "ControllerHandKit.Tests" },
            };

            foreach (KeyValuePair<string, string> pair in expected)
            {
                Asmdef asmdef = Read(pair.Key);

                Assert.AreEqual(pair.Value, asmdef.name,
                    $"The assembly at {pair.Key} calls itself '{asmdef.name}'. Assemblies " +
                    "reference each other BY NAME, so a renamed assembly does not break where it " +
                    "was renamed — it breaks in the other asmdefs that still ask for the old name, " +
                    "and Unity's response to an unresolvable reference is to compile those scripts " +
                    "into Assembly-CSharp instead.");
            }
        }

        [Test]
        public void The_README_ships_with_the_package()
        {
            Assert.IsTrue(File.Exists(Abs(PackageRoot + "/README.md")),
                "No README.md at the package root. Both integration routes, the per-project " +
                "responsibilities and every silent trap live there; a kit whose behaviour is all " +
                "invisible and whose documentation did not ship is a kit that gets reinvented.");
        }

        // ── helpers ─────────────────────────────────────────────────────────────

        private static void AssertOptionalDependency(string asmdefPath, string package, string symbol)
        {
            Asmdef asmdef = Read(asmdefPath);

            AssertContains(asmdef.defineConstraints, symbol,
                $"{asmdefPath} is not constrained on {symbol}, so Unity tries to compile the " +
                $"adapter in every project — including one that has never heard of {package}. The " +
                "import fails on an unresolvable assembly reference before anybody has read a " +
                "README, which for an optional adapter is the package breaking a project it was " +
                "supposed to be invisible to.");

            Assert.IsNotNull(asmdef.versionDefines,
                $"{asmdefPath} declares no versionDefines, so nothing ever defines {symbol}.");

            bool defined = false;
            foreach (VersionDefine define in asmdef.versionDefines)
            {
                if (define != null && define.name == package && define.define == symbol)
                {
                    defined = true;
                    break;
                }
            }

            Assert.IsTrue(defined,
                $"{asmdefPath} is constrained on {symbol}, but no versionDefine sets that symbol " +
                $"from package '{package}'. That combination does not fail loudly — it means the " +
                "assembly is skipped ALWAYS, even in a project that does have the SDK. The adapter " +
                "never compiles, the suppressor cannot be added to any GameObject, and the " +
                "controller meshes render over the hands with an empty console.");
        }

        private static void AssertContains(string[] actual, string expected, string because)
        {
            Assert.IsNotNull(actual, because);
            CollectionAssert.Contains(actual, expected, because);
        }

        private static string Abs(string assetPath)
        {
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (pkg == null) return Path.Combine(Directory.GetCurrentDirectory(), assetPath);

            string relative = assetPath.Substring(pkg.assetPath.Length).TrimStart('/');
            return string.IsNullOrEmpty(relative)
                ? pkg.resolvedPath
                : Path.Combine(pkg.resolvedPath, relative);
        }

        private static string ToProjectPath(string absolute)
        {
            string normAbs = absolute.Replace('\\', '/');
            string root = PackageRoot;
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(root);
            if (pkg != null)
            {
                string resolved = pkg.resolvedPath.Replace('\\', '/').TrimEnd('/');
                if (normAbs.StartsWith(resolved + "/"))
                    return pkg.assetPath + normAbs.Substring(resolved.Length);
            }

            return normAbs.Replace(Directory.GetCurrentDirectory().Replace('\\', '/'), string.Empty)
                          .TrimStart('/');
        }

        private static Asmdef Read(string projectRelative)
        {
            string absolute = Abs(projectRelative);

            Assert.IsTrue(File.Exists(absolute),
                $"No assembly definition at {projectRelative}. Without it the scripts beside it " +
                "fall into the predefined Assembly-CSharp, which sees the whole project — so every " +
                "boundary this package draws stops existing, quietly, and the code goes on " +
                "compiling.");

            Asmdef parsed = JsonUtility.FromJson<Asmdef>(File.ReadAllText(absolute));
            Assert.IsNotNull(parsed, $"{projectRelative} could not be parsed as an asmdef.");
            return parsed;
        }

        /// <summary>
        /// Blanks out comments, string literals and character literals, replacing each character
        /// with a space so every line keeps its number and its length — a failure has to be able to
        /// say <c>file:line</c> and mean it.
        ///
        /// Scoped to code on purpose. A summary that explains why the runtime must not name a
        /// framework has to be free to name it, or the house style and this test contradict each
        /// other and one of them gets deleted. A string literal cannot create a compile-time
        /// dependency, so excluding it costs no detection either.
        /// </summary>
        private static string BlankCommentsAndLiterals(string source)
        {
            var blanked = new System.Text.StringBuilder(source);
            int i = 0;
            int n = source.Length;

            while (i < n)
            {
                char c = source[i];

                if (c == '/' && i + 1 < n && source[i + 1] == '/')
                {
                    while (i < n && source[i] != '\n') { blanked[i] = ' '; i++; }
                    continue;
                }

                if (c == '/' && i + 1 < n && source[i + 1] == '*')
                {
                    blanked[i] = ' ';
                    blanked[i + 1] = ' ';
                    i += 2;
                    while (i < n && !(source[i] == '*' && i + 1 < n && source[i + 1] == '/'))
                    {
                        if (source[i] != '\n' && source[i] != '\r') blanked[i] = ' ';
                        i++;
                    }
                    if (i < n) { blanked[i] = ' '; i++; }
                    if (i < n) { blanked[i] = ' '; i++; }
                    continue;
                }

                if (c == '@' && i + 1 < n && source[i + 1] == '"')
                {
                    blanked[i] = ' ';
                    blanked[i + 1] = ' ';
                    i += 2;
                    while (i < n)
                    {
                        if (source[i] == '"')
                        {
                            blanked[i] = ' ';
                            i++;
                            if (i < n && source[i] == '"') { blanked[i] = ' '; i++; continue; }
                            break;
                        }
                        if (source[i] != '\n' && source[i] != '\r') blanked[i] = ' ';
                        i++;
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    blanked[i] = ' ';
                    i++;
                    while (i < n && source[i] != '\n')
                    {
                        if (source[i] == '\\')
                        {
                            blanked[i] = ' ';
                            i++;
                            if (i < n && source[i] != '\n') { blanked[i] = ' '; i++; }
                            continue;
                        }
                        if (source[i] == quote) { blanked[i] = ' '; i++; break; }
                        blanked[i] = ' ';
                        i++;
                    }
                    continue;
                }

                i++;
            }

            return blanked.ToString();
        }

        // ── the shape of an asmdef, as far as this file needs it ────────────────

        [System.Serializable]
        private class Asmdef
        {
            public string name;
            public string rootNamespace;
            public string[] references;
            public string[] includePlatforms;
            public string[] defineConstraints;
            public VersionDefine[] versionDefines;
            public bool autoReferenced;
        }

        [System.Serializable]
        private class VersionDefine
        {
            public string name;
            public string expression;
            public string define;
        }
    }
}
