The default blob storage implementation in the "deploy" example downloads the generated database
from an the Azure blob specified in a connection string in configuration as shown below:
```json
{
  "blob": {
    "container": "xxx",
    "connectionString": "DefaultEndpointsProtocol=https;AccountName=x;AccountKey=xxxxx"
  }
}
```

The "container" and "connectionString" keys will be used and must have read access.  
The implementation can be used on Azure or replaced with an AWS equivalent.