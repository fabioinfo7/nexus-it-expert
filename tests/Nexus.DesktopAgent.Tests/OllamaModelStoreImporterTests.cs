using System.Security.Cryptography;
using System.Text;
using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class OllamaModelStoreImporterTests
{
    [Fact]
    public async Task ImportKnownStoresAsync_CopiesOllamaStoreLayoutAndPreservesBlobName()
    {
        var root = Path.Combine(Path.GetTempPath(), "aurix-ollama-import-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source", "model");
        var destination = Path.Combine(root, "portable", "Data", "AI", "Models");
        try
        {
            var blobContent = Encoding.UTF8.GetBytes("fake model layer for importer test");
            var digest = Convert.ToHexString(SHA256.HashData(blobContent)).ToLowerInvariant();
            var blobDirectory = Path.Combine(source, "blobs");
            Directory.CreateDirectory(blobDirectory);
            await File.WriteAllBytesAsync(Path.Combine(blobDirectory, "sha256-" + digest), blobContent);

            var manifest = Path.Combine(source, "manifests", "registry.ollama.ai", "library", "sample", "latest");
            Directory.CreateDirectory(Path.GetDirectoryName(manifest)!);
            await File.WriteAllTextAsync(manifest, "{\"schemaVersion\":2}");
            var metadata = Path.Combine(source, "metadata", "catalog.json");
            Directory.CreateDirectory(Path.GetDirectoryName(metadata)!);
            await File.WriteAllTextAsync(metadata, "{}");

            var result = await OllamaModelStoreImporter.ImportKnownStoresAsync(
                destination, Path.Combine(root, "portable"));

            Assert.Contains(source, result.Sources);
            Assert.Equal(3, result.FilesCopied);
            Assert.Equal(blobContent, await File.ReadAllBytesAsync(Path.Combine(destination, "blobs", "sha256-" + digest)));
            Assert.True(File.Exists(Path.Combine(destination, "manifests", "registry.ollama.ai", "library", "sample", "latest")));
            Assert.True(File.Exists(Path.Combine(destination, "metadata", "catalog.json")));
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task ImportKnownStoresAsync_DoesNotOverwriteDifferentExistingBlob()
    {
        var root = Path.Combine(Path.GetTempPath(), "aurix-ollama-import-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source", "model");
        var destination = Path.Combine(root, "portable", "Data", "AI", "Models");
        try
        {
            var blobContent = Encoding.UTF8.GetBytes("source blob");
            var digest = Convert.ToHexString(SHA256.HashData(blobContent)).ToLowerInvariant();
            Directory.CreateDirectory(Path.Combine(source, "blobs"));
            Directory.CreateDirectory(Path.Combine(source, "manifests"));
            await File.WriteAllBytesAsync(Path.Combine(source, "blobs", "sha256-" + digest), blobContent);

            var targetBlob = Path.Combine(destination, "blobs", "sha256-" + digest);
            Directory.CreateDirectory(Path.GetDirectoryName(targetBlob)!);
            await File.WriteAllTextAsync(targetBlob, "different existing content");

            var result = await OllamaModelStoreImporter.ImportKnownStoresAsync(
                destination, Path.Combine(root, "portable"));

            Assert.Equal(1, result.FilesSkipped);
            Assert.Equal("different existing content", await File.ReadAllTextAsync(targetBlob));
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task ImportKnownStoresAsync_IgnoresBlobWithInvalidDigest()
    {
        var root = Path.Combine(Path.GetTempPath(), "aurix-ollama-import-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source", "model");
        var destination = Path.Combine(root, "portable", "Data", "AI", "Models");
        try
        {
            Directory.CreateDirectory(Path.Combine(source, "blobs"));
            Directory.CreateDirectory(Path.Combine(source, "manifests"));
            await File.WriteAllTextAsync(Path.Combine(source, "blobs", "sha256-" + new string('0', 64)), "not matching digest");

            var result = await OllamaModelStoreImporter.ImportKnownStoresAsync(
                destination, Path.Combine(root, "portable"));

            Assert.Equal(1, result.FilesSkipped);
            Assert.Empty(Directory.Exists(Path.Combine(destination, "blobs"))
                ? Directory.GetFiles(Path.Combine(destination, "blobs"))
                : []);
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }
    }
}
