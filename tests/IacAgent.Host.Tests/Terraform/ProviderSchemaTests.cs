using IacAgent.Core;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Tests.Terraform;

/// <summary>
/// The fetch, extract and cache path, driven by a fake Terraform so no provider is downloaded. The
/// JSON below is the real document's shape, confirmed against the AWS provider 5.x on 9 December
/// 2026 — 13 MB, 1526 resource schemas, 608 data source schemas, each with
/// <c>block.attributes</c> and <c>block.block_types</c>.
/// </summary>
public sealed class ProviderSchemaTests
{
    private const string Schema = """
        {
          "format_version": "1.0",
          "provider_schemas": {
            "registry.terraform.io/hashicorp/aws": {
              "provider": { "version": 0, "block": { "attributes": { "region": { "type": "string", "optional": true } } } },
              "resource_schemas": {
                "aws_api_gateway_deployment": {
                  "version": 0,
                  "block": {
                    "attributes": {
                      "stage_name": { "type": "string", "optional": true },
                      "rest_api_id": { "type": "string", "required": true }
                    },
                    "block_types": {
                      "canary_settings": { "nesting_mode": "list" }
                    },
                    "description_kind": "plain"
                  }
                },
                "aws_s3_bucket": {
                  "version": 0,
                  "block": {
                    "attributes": { "bucket": { "type": "string", "optional": true }, "tags": { "type": ["map","string"], "optional": true } },
                    "description_kind": "plain"
                  }
                }
              },
              "data_source_schemas": {
                "aws_caller_identity": {
                  "version": 0,
                  "block": { "attributes": { "account_id": { "type": "string", "computed": true } } }
                }
              }
            }
          }
        }
        """;

    [Fact]
    public async Task LoadAsync_FirstCall_InitialisesThenReadsTheSchema()
    {
        await InDirectory(async cache =>
        {
            var terraform = new FakeTerraform(Schema);

            var index = await ProviderSchema.LoadAsync(terraform, "~> 5.0", CancellationToken.None, cache);

            Assert.NotNull(index);
            Assert.Equal(["init", "providers"], terraform.Commands);
            Assert.Contains("aws_s3_bucket", index.Resources.Keys);
        });
    }

    /// <summary>
    /// The whole reason for a cache. Measured on 9 December: the schema itself takes two seconds, but
    /// the <c>terraform init</c> in front of it costs around 28 seconds even with a warm plugin cache,
    /// which would cost more than the repair iteration the tool saves.
    /// </summary>
    [Fact]
    public async Task LoadAsync_SecondCall_RunsNoTerraformAtAll()
    {
        await InDirectory(async cache =>
        {
            await ProviderSchema.LoadAsync(new FakeTerraform(Schema), "~> 5.0", CancellationToken.None, cache);
            var second = new FakeTerraform(Schema);

            var index = await ProviderSchema.LoadAsync(second, "~> 5.0", CancellationToken.None, cache);

            Assert.Empty(second.Commands);
            Assert.NotNull(index);
            Assert.Contains("Yes.", index.Describe("aws_s3_bucket", "tags"), StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task LoadAsync_DifferentConstraint_IsCachedSeparately()
    {
        await InDirectory(async cache =>
        {
            await ProviderSchema.LoadAsync(new FakeTerraform(Schema), "~> 5.0", CancellationToken.None, cache);
            var other = new FakeTerraform(Schema);

            await ProviderSchema.LoadAsync(other, "~> 4.0", CancellationToken.None, cache);

            Assert.Equal(["init", "providers"], other.Commands);
        });
    }

    [Fact]
    public async Task LoadAsync_DataSources_AreKeptUnderTheDataPrefix()
    {
        await InDirectory(async cache =>
        {
            var index = await ProviderSchema.LoadAsync(new FakeTerraform(Schema), null, CancellationToken.None, cache);

            Assert.Contains("data.aws_caller_identity", index!.Resources.Keys);
            Assert.DoesNotContain("aws_caller_identity", index.Resources.Keys);
        });
    }

    [Fact]
    public async Task LoadAsync_BlockTypesAndAttributes_StayApart()
    {
        await InDirectory(async cache =>
        {
            var index = await ProviderSchema.LoadAsync(new FakeTerraform(Schema), null, CancellationToken.None, cache);

            var shape = index!.Resources["aws_api_gateway_deployment"];
            Assert.Equal(["rest_api_id", "stage_name"], shape.Attributes);
            Assert.Equal(["canary_settings"], shape.Blocks);
        });
    }

    /// <summary>
    /// A machine without Terraform, or without the network to fetch a provider, must not break a run.
    /// The agent is told the check could not be made and to let the gates decide.
    /// </summary>
    [Fact]
    public async Task LoadAsync_InitFails_ReturnsNullWithoutThrowing()
    {
        await InDirectory(async cache =>
        {
            var index = await ProviderSchema.LoadAsync(
                new FakeTerraform(Schema) { InitExitCode = 1 },
                "~> 5.0",
                CancellationToken.None,
                cache);

            Assert.Null(index);
        });
    }

    [Fact]
    public async Task LoadAsync_TerraformMissing_ReturnsNullWithoutThrowing()
    {
        await InDirectory(async cache =>
        {
            var index = await ProviderSchema.LoadAsync(new MissingTerraform(), "~> 5.0", CancellationToken.None, cache);

            Assert.Null(index);
        });
    }

    [Fact]
    public async Task LoadAsync_SchemaIsNotJson_ReturnsNullAndCachesNothing()
    {
        await InDirectory(async cache =>
        {
            var index = await ProviderSchema.LoadAsync(new FakeTerraform("not json"), "~> 5.0", CancellationToken.None, cache);

            Assert.Null(index);
            Assert.False(Directory.Exists(cache) && Directory.EnumerateFiles(cache).Any());
        });
    }

    private static async Task InDirectory(Func<string, Task> test)
    {
        var directory = Directory.CreateTempSubdirectory("iacagent-schema-test-").FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class FakeTerraform(string schema) : IProcessRunner
    {
        public List<string> Commands { get; } = [];

        public int InitExitCode { get; init; }

        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            Commands.Add(arguments[0]);
            return Task.FromResult(arguments[0] switch
            {
                "init" => new ProcessResult(InitExitCode, string.Empty, string.Empty),
                "providers" => new ProcessResult(0, schema, string.Empty),
                _ => new ProcessResult(1, string.Empty, "unexpected"),
            });
        }
    }

    private sealed class MissingTerraform : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("terraform was not found on PATH.");
        }
    }
}
