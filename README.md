# Typesense-dotnet

.net client for [Typesense.](https://github.com/typesense/typesense)

[Typesense](https://typesense.org) is an open source search engine for developers and AI agents. It combines typo-tolerant keyword search with vector, semantic, hybrid, and geo search through one REST API. The quickest way to get a server is [Typesense Cloud](https://cloud.typesense.org), which runs it as a managed cluster. The server is open source, so you can also self-host it.

You can get the NuGet package [here.](https://www.nuget.org/packages/Typesense/)

```shell
dotnet add package Typesense
```

Feel free to make issues or create pull requests if you find any bugs or there are missing features.

## Documentation

- [Typesense API reference](https://typesense.org/docs/latest/api/): every endpoint.
- [Build a search application](https://typesense.org/docs/guide/building-a-search-application.html): a walk-through from creating a collection to the first search.
- [llms.txt](https://typesense.org/docs/llms.txt): an index of the documentation for LLMs and coding agents. [llms-full.txt](https://typesense.org/docs/llms-full.txt) has the whole documentation in one file.

## Get a Typesense server

To use this client you need a Typesense host and an API key.

- **Typesense Cloud:** a managed cluster, with no servers to run or upgrade. [Create a cluster](https://cloud.typesense.org), then generate API keys from the cluster's page. Your nodes look like `xxx.a1.typesense.net`, on port `443` over `https`. A new account can start with a free-tier cluster.
- **Self-hosted:** run the open source server on your own infrastructure. With Docker:

  ```shell
  docker run -p 127.0.0.1:8108:8108 -v "$(pwd)/typesense-data:/data" typesense/typesense:30.2 \
    --data-dir /data --api-key=xyz --enable-cors
  ```

  Your node is then `localhost`, on port `8108` over `http`. See the [installation guide](https://typesense.org/docs/guide/install-typesense.html) for packages and binaries.

Both run the same server and API, so this client works the same with either.

## Setup

Setup in service collection so it can be dependency injected. The `AddTypesenseClient` can be found in the `Typesense.Setup` namespace. Remember to change the settings to match your Typesense service. Right now you can specify multiple nodes, but the implementation has not been completed yet, so if you want to use this for multiple nodes, then put a load balancer in front of your services and point the settings to your load balancer.
If you are using externally hosted Typesense, like Typesense Cloud, it is recommended to enable HTTP compression to lower response times and reduce traffic.

```c#
var provider = new ServiceCollection()
    .AddTypesenseClient(config =>
    {
        config.ApiKey = "YOUR_API_KEY";
        config.SearchApiKey = "YOUR_SEARCH_ONLY_API_KEY"; // optional
        config.Nodes = new List<Node>
        {
            // For a local server: new Node("localhost", "8108", "http")
            new Node("xxx.a1.typesense.net", "443", "https")
        };
    }, enableHttpCompression: true).BuildServiceProvider();
```

After that you can get it from the `provider` instance or dependency inject it.
```c#
var typesenseClient = provider.GetService<ITypesenseClient>();
```

## Create collection

When you create the collection, you can specify each field with `name`, `type` and if it should be a `facet`, an `optional` or an `indexed` field.

``` c#
var schema = new Schema(
    "Addresses",
    new List<Field>
    {
        new Field("house_number", FieldType.Int32, false),
        new Field("access_address", FieldType.String, false, true),
        new Field("metadata_notes", FieldType.String, false, true, false),
    },
    "house_number");

var createCollectionResult = await typesenseClient.CreateCollection(schema);
```

The example uses `camelCase` by default for field names, but you override this on the document you want to insert. Below is an example using `snake_case`.

```C#
public class Address
{
    [JsonPropertyName("id")]
    public string Id { get; set; }
    [JsonPropertyName("house_number")]
    public int HouseNumber { get; set; }
    [JsonPropertyName("access_address")]
    public string AccessAddress { get; set; }
    [JsonPropertyName("metadata_notes")]
    public string MetadataNotes { get; set; }
}
```

## Update collection

Update existing collection.

```C#
var updateSchema = new UpdateSchema(new List<UpdateSchemaField>
{
    // Example deleting existing field.
    new UpdateSchemaField("metadata_notes", drop: true),
    // Example adding a new field.
    new UpdateSchemaField("city", FieldType.String, facet: false, optional: true)
});

var updateCollectionResponse = await typesenseClient.UpdateCollection("Addresses", updateSchema);
```

## Index document

```c#
var address = new Address
{
    Id = "1",
    HouseNumber = 2,
    AccessAddress = "Smedgade 25B"
};

var createDocumentResult = await typesenseClient.CreateDocument<Address>("Addresses", address);
```

## Upsert document

```c#
var address = new Address
{
    Id = "1",
    HouseNumber = 2,
    AccessAddress = "Smedgade 25B"
};

var upsertResult = await typesenseClient.UpsertDocument<Address>("Addresses", address);
```

## Search document in collection

```c#
var query = new SearchParameters("Smed", "access_address");
var searchResult = await typesenseClient.Search<Address>("Addresses", query);
```

## Search grouped

```c#
var query = new GroupedSearchParameters("Stark", "company_name", "country");
var response = await _client.SearchGrouped<Company>("companies", query);
```

## Multi search documents

Multi search goes from one query to four, if you need more than that please open an issue and I'll implement more.

Example of using a single query in multi-search.

```c#
var query = new MultiSearchParameters("companies", "Stark", "company_name");

var response = await _client.MultiSearch<Company>(query);
```


Example of using two queries in multi-search.

```c#
var queryOne = new MultiSearchParameters("companies", "Stark", "company_name");
var queryTwo = new MultiSearchParameters("employees", "Kenny", "person_name");

var (r1, r2) = await _client.MultiSearch<Company, Employee>(queryOne, queryTwo);
```

Example of using a three queries in multi-search (you get the pattern currently it goes up to four.).

```c#
var queryOne = new MultiSearchParameters("companies", "Stark", "company_name");
var queryTwo = new MultiSearchParameters("employees", "Kenny", "person_name");
var queryThree = new MultiSearchParameters("companies", "Awesome Corp.", "company_name");

var (r1, r2, r3) = await _client.MultiSearch<Company, Employee, Company>(queryOne, queryTwo, queryThree);
```

## Search with Scoped Search key

```c#
var searchResults = await _client
    .WithSearchScope(new ScopedSearchParameters { CacheTtl = 10 })
    .MultiSearch<object>(searchParameters);
```

> **Note** To use the `WithSearchScope` method, the `SearchApiKey` property in the `Config` object must be set. The key **must only have the `documents:search` permission** and no other permissions.

> **Note:** The `cache_ttl` parameter can only be set and enforced via a scoped search key. If passed directly in search parameters, its value will be ignored and the default of `60` (seconds) will be used instead.

## Vector search

Typesense supports the ability to add embeddings generated by your Machine Learning models to each document, and then doing a nearest-neighbor search on them. This lets you build features like similarity search, recommendations, semantic search, visual search, etc. Here is an example of how to create a vector schema, a vector document, and perform a multi search using a vector as a query parameter.

```c#
const string COLLECTION_NAME = "address_vector_search";

var schema = new Schema(
    COLLECTION_NAME,
    new List<Field>
    {
        new Field("vec", FieldType.FloatArray, 4)
    });

_ = await _client.CreateCollection(schema);

await _client.CreateDocument(
    COLLECTION_NAME,
    new AddressVectorSearch()
    {
        Id = "0",
        Vec = new float[] { 0.04F, 0.234F, 0.113F, 0.001F }
    });

var query = new MultiSearchParameters(COLLECTION_NAME, "*")
{
    // vec:([0.96826, 0.94, 0.39557, 0.306488], k:100)
    VectorQuery = new(
        vector: new float[] { 0.96826F, 0.94F, 0.39557F, 0.306488F },
        k: 100)
};

var response = await _client.MultiSearch<AddressVectorSearch>(query);
```

## Retrieve a document on id

```c#
var retrievedDocument = await typesenseClient.RetrieveDocument<Address>("Addresses", "1");
```

## Update document on id

```c#
var address = new Address
{
    Id = "1",
    HouseNumber = 2,
    AccessAddress = "Smedgade 25B"
};

var updateDocumentResult = await typesenseClient.UpdateDocument<Address>("Addresses", "1", address);
```

## Delete document on id

```c#
var deleteResult = await typesenseClient.DeleteDocument<Address>("Addresses", "1");
```

## Update documents using filter

```c#
var updateResult = await typesenseClient.UpdateDocuments("Addresses", new { access_address = "Smedgade 25C" }, "house_number:=2");
```

## Delete documents using filter

```c#
var deleteResult = await typesenseClient.DeleteDocuments("Addresses", "house_number:>=3", 100);
```

## Drop a collection on name

```c#
var deleteCollectionResult = await typesenseClient.DeleteCollection("Addresses");
```

## Import documents

The default batch size is `40`.
The default ImportType is `Create`.
You can pick between three different import types `Create`, `Upsert`, `Update`.
The returned values are a list of `ImportResponse` that contains a `success code`, `error` and the failed `document` as a string representation.

```c#

var importDocumentResults = await typesenseClient.ImportDocuments<Address>("Addresses", addresses, 40, ImportType.Create);
```

## Export documents

```c#
var addresses = await typesenseClient.ExportDocuments<Address>("Addresses");
```

## Api keys


### Create key

`ExpiresAt` is optional.
`Value` is optional.

```c#
var apiKey = new Key(
    "Example key one",
    new[] { "*" },
    new[] { "*" });

var createdKey = await typesenseClient.CreateKey(apiKey);
```

### Retrieve key

```c#
var retrievedKey = await typesenseClient.RetrieveKey(0);
```

### List keys

```c#
var keys = await typesenseClient.ListKeys();
```

### Delete key

```c#
var deletedKey = await typesenseClient.DeleteKey(0);
```

### Generate Scoped Search key

```c#
var scopedSearchKey = typesenseClient.GenerateScopedSearchKey("MainOrParentAPIKey", "{\"filter_by\":\"accessible_to_user_ids:2\"}");
```

## Curation

While Typesense makes it really easy and intuitive to deliver great search results, sometimes you might want to promote certain documents over others. Or, you might want to exclude certain documents from a query's result set.

Using curation sets, you can include or exclude specific documents for a given query. A curation set is created on its own and then attached to one or more collections. Read more [here.](https://typesense.org/docs/latest/api/curation.html)


### Upsert curation set

```c#
var curationSet = new CurationSetSchema([
    new SearchOverride("addresses-override", new Rule("Sul", "exact"))
    {
        Includes = [new Include("2", 1)],
    }
]);

var upsertCurationSetResponse = await typesenseClient.UpsertCurationSet("addresses-curation", curationSet);

// Attach the curation set to a collection
var updateCollectionResponse = await typesenseClient.UpdateCollection(
    "Addresses", new UpdateSchema(curationSets: ["addresses-curation"]));
```

### List all curation sets

```c#
var listCurationSets = await typesenseClient.ListCurationSets();
```

### Retrieve curation set

```c#
var retrieveCurationSet = await typesenseClient.RetrieveCurationSet("addresses-curation");
```

### Delete curation set

```c#
var deleteCurationSet = await typesenseClient.DeleteCurationSet("addresses-curation");
```

## Collection alias

An alias is a virtual collection name that points to a real collection. Read more [here.](https://typesense.org/docs/latest/api/collection-alias.html)

### Upsert collection alias

```c#
var upsertCollectionAlias = await typesenseClient.UpsertCollectionAlias("Address_Alias", new CollectionAlias("Addresses"));
```

### List all collection aliases

```c#
var listCollectionAliases = await typesenseClient.ListCollectionAliases();
```

### Retrieve collection alias

```c#
var retrieveCollectionAlias = await typesenseClient.RetrieveCollectionAlias("Address_Alias");
```

### Delete collection alias

```c#
var deleteCollectionAlias = await typesenseClient.DeleteCollectionAlias("Address_Alias");
```

## Synonyms

The synonyms feature allows you to define search terms that should be considered equivalent. For eg: when you define a synonym for sneaker as shoe, searching for sneaker will now return all records with the word shoe in them, in addition to records with the word sneaker. Synonyms are grouped in synonym sets, which you attach to collections. Read more [here.](https://typesense.org/docs/latest/api/synonyms.html)

### Upsert synonym set

```c#
var upsertSynonymSet = await typesenseClient.UpsertSynonymSet(
    "addresses-synonyms",
    new SynonymSetSchema([
        new SynonymSchema("address-synonym", ["Sultan", "Soltan", "Softan"])
    ]));

// Attach the synonym set to a collection
var updateCollectionResponse = await typesenseClient.UpdateCollection(
    "Addresses", new UpdateSchema(synonymSets: ["addresses-synonyms"]));
```

### Retrieve a synonym set

```c#
var retrieveSynonymSet = await typesenseClient.RetrieveSynonymSet("addresses-synonyms");
```

### List all synonym sets

```c#
var listSynonymSets = await typesenseClient.ListSynonymSets();
```

### Delete synonym set

```c#
var deleteSynonymSet = await typesenseClient.DeleteSynonymSet("addresses-synonyms");
```

## Metrics

Get current RAM, CPU, Disk & Network usage metrics.

```c#
var metrics = await typesenseClient.RetrieveMetrics();
```

## Stats

Get stats about API endpoints.

```c#
var stats = await typesenseClient.RetrieveStats();
```

## Health

Get the health status of the Typesense server.

```c#
var health = await typesenseClient.RetrieveHealth();
```

## Snapshot

Asynchronously initiates a snapshot operation on the Typesense server.

```c#
var snapshotResponse = await typesenseClient.CreateSnapshot("/my_snapshot_path");
```
## Disk Compaction

Asynchronously initiates the running of a compaction of the underlying RocksDB database.

```c#
var diskCompactionResponse = await typesenseClient.CompactDisk();
```

### Typesense API Errors

Typesense API exceptions in the [Typesense-api-errors](https://typesense.org/docs/latest/api/api-errors.html) spec.

| Type                                       | Description                                                                |
|:-------------------------------------------|:---------------------------------------------------------------------------|
| `TypesenseApiException`                    | Base exception type for Typesense api exceptions.                          |
| `TypesenseApiBadRequestException`          | Bad Request - The request could not be understood due to malformed syntax. |
| `TypesenseApiUnauthorizedException`        | Unauthorized - Your API key is wrong.                                      |
| `TypesenseApiNotFoundException`            | Not Found - The requested resource is not found.                           |
| `TypesenseApiConflictException`            | Conflict - When a resource already exists.                                 |
| `TypesenseApiUnprocessableEntityException` | Unprocessable Entity - Request is well-formed, but cannot be processed.    |
| `TypesenseApiServiceUnavailableException`  | Service Unavailable - We’re temporarily offline. Please try again later.   |

## Using Typesense with AI coding agents

Coding agents write better Typesense code when they read the current docs instead of relying on training data.

- Add this to your project's `AGENTS.md` (or `CLAUDE.md`, `.cursor/rules`, or your agent's equivalent):

  ```markdown
  This project uses Typesense through the Typesense .NET client (https://github.com/typesense/typesense-dotnet).
  - Docs index for agents: https://typesense.org/docs/llms.txt
  - .NET usage: https://github.com/typesense/typesense-dotnet#readme (the Typesense docs have no .NET code samples)
  - Use a search-only API key in any client-side code; keep the admin key on the server.
  ```

- If you use Typesense Cloud, connect your agent to the [Typesense Cloud MCP server](https://typesense.org/docs/guide/typesense-cloud/mcp-server.html) so it can create clusters and collections, import and search data, and manage API keys, within the permissions you grant when you connect it. In Claude Code, add the server:

  ```shell
  claude mcp add --transport http typesense-cloud https://cloud.typesense.org/mcp/v1
  ```

  Then open a new Claude Code session, run `/mcp`, select `typesense-cloud`, and choose Authenticate. The guide covers Codex, Cursor, VS Code, ChatGPT, and other MCP clients.

## Tests

Running all tests.

```sh
dotnet test
```

### Running only unit tests
```sh
dotnet test --filter Category=Unit
```

### Running integration tests

```sh
dotnet test --filter Category=Integration
```

To run integration tests, you can execute Typesense in a docker container by using the command below. The process utilizes the `/tmp/data` folder however, if you prefer to place it in a different directory, you can modify the path accordingly.


```sh
docker run -p 8108:8108 -v/tmp/data:/data typesense/typesense:30.2 --data-dir /data --api-key=key
```

### Using Nix

The repository has a Nix flake for Apple Silicon Macs and Linux. Its shell has the .NET 10 SDK, the .NET 8 runtime and Typesense 30.2, so you can start Typesense without docker:

```sh
nix develop
typesense-server --data-dir "$(mktemp -d)" --api-key=key
```

Then run `dotnet test` from a second `nix develop` shell. Typesense builds for macOS don't report CPU metrics, so `Can_retrieve_metrics` fails against a server started this way on a Mac. Use the docker container for that test.
