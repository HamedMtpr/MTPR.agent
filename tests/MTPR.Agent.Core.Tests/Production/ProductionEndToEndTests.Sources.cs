namespace MTPR.Agent.Core.Tests.Production;

public partial class ProductionEndToEndTests
{
    private const string libraryProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>
        </Project>
        """;

    private const string testProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <IsTestProject>true</IsTestProject>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
            <PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
            <PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" />
          </ItemGroup>
        </Project>
        """;

    private const string greeter =
        """
        namespace App;

        /// <summary>
        /// Greets people.
        /// </summary>
        public static class Greeter
        {
            /// <summary>
            /// Returns the greeting for a name.
            /// </summary>
            public static string Greet(string name) => $"Hello, {name}!";
        }
        """;

    private const string greeterWithFarewell =
        """
        namespace App;

        /// <summary>
        /// Greets people.
        /// </summary>
        public static class Greeter
        {
            /// <summary>
            /// Returns the greeting for a name.
            /// </summary>
            public static string Greet(string name) => $"Hello, {name}!";

            /// <summary>
            /// Returns the farewell for a name.
            /// </summary>
            public static string Farewell(string name) => $"Goodbye, {name}!";
        }
        """;

    private const string greeterTests =
        """
        namespace App.Tests;

        public class GreeterTests
        {
            [Xunit.Fact]
            public void Greet_Should_NameThePerson() => Xunit.Assert.Equal("Hello, Ada!", Greeter.Greet("Ada"));
        }
        """;

    private const string greeterTestsWithFarewell =
        """
        namespace App.Tests;

        public class GreeterTests
        {
            [Xunit.Fact]
            public void Greet_Should_NameThePerson() => Xunit.Assert.Equal("Hello, Ada!", Greeter.Greet("Ada"));

            [Xunit.Fact]
            public void Farewell_Should_NameThePerson() => Xunit.Assert.Equal("Goodbye, Ada!", Greeter.Farewell("Ada"));
        }
        """;

    private const string farewellTests =
        """
        namespace App.Tests;

        public class FarewellTests
        {
            [Xunit.Fact]
            public void Farewell_Should_NameThePerson() => Xunit.Assert.Equal("Goodbye, Ada!", Greeter.Farewell("Ada"));
        }
        """;

    // The tests of the project run as a command of the agent. This one passes only when the command sees what the host configured
    // for commands and does not see the key of the provider, which the agent itself has in its environment.
    private const string environmentTestsTemplate =
        """
        namespace App.Tests;

        public class EnvironmentTests
        {
            [Xunit.Fact]
            public void Commands_Should_SeeTheStage_AndNotTheKeyOfTheProvider()
            {
                Xunit.Assert.Equal("agent", System.Environment.GetEnvironmentVariable("APP_STAGE"));
                Xunit.Assert.Null(System.Environment.GetEnvironmentVariable("{ProviderKeyVariable}"));
            }
        }
        """;
}
