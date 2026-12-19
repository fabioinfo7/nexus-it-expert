using Nexus.App.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class SecurityActionPolicyStoreTests
{
    [Fact]
    public void ReadOnlyActionsAreAuthorizedByDefaultAndWriteActionsAreNot()
    {
        var root = Path.Combine(Path.GetTempPath(), "AurixPolicyTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SecurityActionPolicyStore(root);
            Assert.True(store.IsAuthorized("local_inventory_read"));
            Assert.True(store.IsAuthorized("remote_inventory_read"));
            Assert.True(store.IsAuthorized("remote_details_read"));
            Assert.False(store.IsAuthorized("restart_service"));
            Assert.False(store.IsAuthorized("delete_files_data"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void PermissionChangesPersistAcrossStoreInstances()
    {
        var root = Path.Combine(Path.GetTempPath(), "AurixPolicyTests", Guid.NewGuid().ToString("N"));
        try
        {
            var first = new SecurityActionPolicyStore(root);
            first.SetAuthorized("remote_inventory_read", false);
            var second = new SecurityActionPolicyStore(root);
            Assert.False(second.IsAuthorized("remote_inventory_read"));
            second.SetAuthorized("remote_inventory_read", true);
            Assert.True(new SecurityActionPolicyStore(root).IsAuthorized("remote_inventory_read"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void NotYetAvailableActionsCannotBeAuthorized()
    {
        var root = Path.Combine(Path.GetTempPath(), "AurixPolicyTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SecurityActionPolicyStore(root);
            Assert.False(store.IsAuthorized("restart_service"));
            Assert.Throws<InvalidOperationException>(() => store.SetAuthorized("restart_service", true));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
