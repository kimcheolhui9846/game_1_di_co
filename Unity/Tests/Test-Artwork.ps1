# Compile the production artwork loader with a stand-in for Unity's resource API.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$path = Join-Path $PSScriptRoot '..\Assets\Reorder\Artwork.cs'
if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
    throw 'Artwork.cs is required to load the six shared textures.'
}
$source = Get-Content -LiteralPath $path -Raw
$harness = @'
namespace UnityEngine
{
    using System.Collections.Generic;

    public sealed class Texture2D { }

    public static class Resources
    {
        internal static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        internal static readonly List<string> Requests = new List<string>();

        public static T Load<T>(string path) where T : class
        {
            Requests.Add(path);
            Texture2D texture;
            return Textures.TryGetValue(path, out texture) ? texture as T : null;
        }
    }
}

namespace Reorder
{
    using System;
    using System.Linq;
    using UnityEngine;

    public static class ArtworkTests
    {
        static readonly string[] Paths = {
            "Reorder/lucid", "Reorder/aria", "Reorder/raven",
            "Reorder/warden", "Reorder/platform", "Reorder/motion"
        };

        public static void Run()
        {
            foreach (string path in Paths) Resources.Textures.Add(path, new Texture2D());
            var first = new Artwork();
            AssertRequests();
            AssertReferences(first);

            Texture2D[] original = TexturesOf(first);
            foreach (string missing in Paths)
            {
                Resources.Textures.Remove(missing);
                Resources.Requests.Clear();
                var next = new Artwork();
                AssertRequests();
                AssertReferences(next);
                Assert(original.SequenceEqual(TexturesOf(first)),
                    "Loading another Artwork leaves the existing texture references intact.");
                Resources.Textures.Add(missing, new Texture2D());
            }
        }

        static void AssertRequests()
        {
            Assert(Resources.Requests.Count == Paths.Length, "Expected exactly six texture load requests.");
            foreach (string path in Paths)
                Assert(Resources.Requests.Count(request => request == path) == 1, "Expected one request for " + path);
        }

        static void AssertReferences(Artwork artwork)
        {
            Texture2D[] actual = TexturesOf(artwork);
            for (int i = 0; i < Paths.Length; i++)
            {
                Texture2D expected;
                Resources.Textures.TryGetValue(Paths[i], out expected);
                Assert(ReferenceEquals(actual[i], expected), "Expected the exact texture for " + Paths[i]);
            }
        }

        static Texture2D[] TexturesOf(Artwork artwork)
        {
            return new[] { artwork.Lucid, artwork.Aria, artwork.Raven, artwork.Warden, artwork.Platform, artwork.Motion };
        }

        static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
'@

Add-Type -TypeDefinition "$source`n$harness"
[Reorder.ArtworkTests]::Run()
Write-Output 'Artwork tests passed.'
