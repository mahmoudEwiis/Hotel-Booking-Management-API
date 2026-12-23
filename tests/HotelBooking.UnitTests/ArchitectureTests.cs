using System.Reflection;
using HotelBooking.Application.Common.Models;
using HotelBooking.Domain.Common;

namespace HotelBooking.UnitTests;

public class ArchitectureTests
{
    [Fact]
    public void Domain_depends_only_on_the_base_class_library()
    {
        Assert.All(ReferencesOf(typeof(BaseEntity).Assembly), name => Assert.StartsWith("System.", name));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_web()
    {
        Assert.DoesNotContain(ReferencesOf(typeof(ApiResponse).Assembly), name =>
            name.StartsWith("HotelBooking.Infrastructure") ||
            name.StartsWith("HotelBooking.API") ||
            name.StartsWith("Microsoft.EntityFrameworkCore") ||
            name.StartsWith("Microsoft.AspNetCore"));
    }

    private static IEnumerable<string> ReferencesOf(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!);
}
