The default blob storage implementation in the "deploy" example uploads the generated database
to an the Azure blob specified in a connection string in configuration as shown below:
```json
{
  "blob": {
    "container": "xxx",
    "connectionString": "DefaultEndpointsProtocol=https;AccountName=x;AccountKey=xxxxx",
     "notifyUrl":  "https://example.com/refresh-data"
  }
}
```

The "container" and "connectionString" keys will be used and must have write access.  
The implementation can be used on Azure or replaced with an AWS equivalent.
The "notifyUrl" is optional.  If it exists, a HTTP GET request will be sent to the specified URL
to let the remote service know a new database is available.