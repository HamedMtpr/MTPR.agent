namespace MTPR.Agent.Core.Tests.Knowledge;

public partial class KnowledgeEndToEndTests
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

    private const string conventions =
        """
        # Conventions

        ## Operations

        Every operation of the calculator is a static method with a test of its own.

        ## Releases

        A release is tagged after the changelog was updated.
        """;

    private const string calculator =
        """
        namespace App;

        /// <summary>
        /// Calculates with whole numbers.
        /// </summary>
        public static class Calculator
        {
            /// <summary>
            /// Returns the sum of two numbers.
            /// </summary>
            public static int Add(int a, int b) => a + b;
        }
        """;

    private const string calculatorWithSubtract =
        """
        namespace App;

        /// <summary>
        /// Calculates with whole numbers.
        /// </summary>
        public static class Calculator
        {
            /// <summary>
            /// Returns the sum of two numbers.
            /// </summary>
            public static int Add(int a, int b) => a + b;

            /// <summary>
            /// Returns the difference of two numbers.
            /// </summary>
            public static int Subtract(int a, int b) => a - b;
        }
        """;

    private const string calculatorTests =
        """
        namespace App.Tests;

        public class CalculatorTests
        {
            [Xunit.Fact]
            public void Adds() => Xunit.Assert.Equal(5, Calculator.Add(2, 3));
        }
        """;

    private const string calculatorTestsWithSubtract =
        """
        namespace App.Tests;

        public class CalculatorTests
        {
            [Xunit.Fact]
            public void Adds() => Xunit.Assert.Equal(5, Calculator.Add(2, 3));

            [Xunit.Fact]
            public void Subtracts() => Xunit.Assert.Equal(1, Calculator.Subtract(3, 2));
        }
        """;
}
