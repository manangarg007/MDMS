using System.Reflection;
using MDMS.API.Controllers;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Common;
using MDMS.Infrastructure.Persistence;

namespace MDMS.Tests.Architecture;

public class ArchitectureBoundaryTests
{
    private static readonly Assembly DomainAssembly = typeof(BaseEntity).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IApplicationDbContext).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(ApplicationDbContext).Assembly;
    private static readonly Assembly ApiAssembly = typeof(HealthController).Assembly;

    [Fact]
    public void Domain_Should_Not_Reference_Other_Mdms_Or_Framework_Infrastructure()
    {
        var referencedNames = DomainAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(referencedNames, name => name.StartsWith("MDMS.", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedNames, name => name.Contains("EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedNames, name => name.Contains("AspNetCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure_Api_Or_Web()
    {
        var referencedNames = ApplicationAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain("MDMS.Infrastructure", referencedNames);
        Assert.DoesNotContain("MDMS.API", referencedNames);
        Assert.DoesNotContain("MDMS.Web", referencedNames);
        Assert.DoesNotContain(referencedNames, name => name.Contains("EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedNames, name => name.Contains("AspNetCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Infrastructure_Should_Not_Reference_Api_Or_Web()
    {
        var referencedNames = InfrastructureAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain("MDMS.API", referencedNames);
        Assert.DoesNotContain("MDMS.Web", referencedNames);
    }

    [Fact]
    public void Api_Should_Not_Reference_Web()
    {
        var referencedNames = ApiAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain("MDMS.Web", referencedNames);
    }
}
