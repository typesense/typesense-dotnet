using AwesomeAssertions;
using Microsoft.Extensions.Options;
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Typesense.Setup;
using Xunit;

namespace Typesense.Tests;

[Trait("Category", "Unit")]
public class TypesenseClientUrlEncodingTests
{
    private const string Name = "a/b?c#d e%2Ff";
    private const string EncodedName = "a%2Fb%3Fc%23d%20e%252Ff";

    private sealed record Document(string Id);

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string PathAndQuery { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            PathAndQuery = request.RequestUri.PathAndQuery;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        }
    }

    public static TheoryData<string, Func<ITypesenseClient, Task>, string> Requests => new()
    {
        { "RetrieveDocument", c => c.RetrieveDocument<Document>(Name, Name), $"/collections/{EncodedName}/documents/{EncodedName}" },
        { "UpdateDocument", c => c.UpdateDocument(Name, Name, new Document("1")), $"/collections/{EncodedName}/documents/{EncodedName}" },
        { "UpdateDocument (string)", c => c.UpdateDocument<Document>(Name, Name, "{}"), $"/collections/{EncodedName}/documents/{EncodedName}" },
        { "DeleteDocument", c => c.DeleteDocument<Document>(Name, Name), $"/collections/{EncodedName}/documents/{EncodedName}" },
        { "CreateDocument", c => c.CreateDocument(Name, new Document("1")), $"/collections/{EncodedName}/documents" },
        { "UpsertDocument", c => c.UpsertDocument(Name, new Document("1")), $"/collections/{EncodedName}/documents?action=upsert" },
        { "UpdateDocuments", c => c.UpdateDocuments(Name, new Document("1"), "x:1"), $"/collections/{EncodedName}/documents?filter_by=x%3A1&action=update" },
        { "DeleteDocuments", c => c.DeleteDocuments(Name, "x:1"), $"/collections/{EncodedName}/documents?filter_by=x%3A1&batch_size=40" },
        { "TruncateCollection", c => c.TruncateCollection(Name), $"/collections/{EncodedName}/documents?truncate=true&filter_by=" },
        { "RetrieveCollection", c => c.RetrieveCollection(Name), $"/collections/{EncodedName}" },
        { "DeleteCollection", c => c.DeleteCollection(Name), $"/collections/{EncodedName}" },
        { "RetrieveCollectionAlias", c => c.RetrieveCollectionAlias(Name), $"/aliases/{EncodedName}" },
        { "DeleteCollectionAlias", c => c.DeleteCollectionAlias(Name), $"/aliases/{EncodedName}" },
        { "RetrieveSynonymSet", c => c.RetrieveSynonymSet(Name), $"/synonym_sets/{EncodedName}" },
        { "DeleteSynonymSet", c => c.DeleteSynonymSet(Name), $"/synonym_sets/{EncodedName}" },
        { "RetrieveCurationSet", c => c.RetrieveCurationSet(Name), $"/curation_sets/{EncodedName}" },
        { "DeleteCurationSet", c => c.DeleteCurationSet(Name), $"/curation_sets/{EncodedName}" },
    };

    [Theory]
    [MemberData(nameof(Requests), DisableDiscoveryEnumeration = true)]
    public async Task Names_and_ids_are_encoded_in_the_request_path(string method, Func<ITypesenseClient, Task> send, string expected)
    {
        using var handler = new RecordingHandler();
        using var httpClient = new HttpClient(handler);
        var config = Options.Create(new Config([new Node("localhost", "8108", "http", "")], "key"));

        await send(new TypesenseClient(config, httpClient));

        handler.PathAndQuery.Should().Be(expected, because: "{0} must send names and ids as a single path segment", method);
    }
}
