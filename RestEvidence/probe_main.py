import asyncio,json
from pathlib import Path
from mcp import ClientSession
from mcp.client.streamable_http import streamablehttp_client
def payload(r):return r.model_dump(mode='json',exclude_none=True)
async def main():
 async with asyncio.timeout(45):
  async with streamablehttp_client('http://127.0.0.1:8080/mcp',timeout=5,sse_read_timeout=20) as (read,write,_):
   async with ClientSession(read,write) as client:
    await client.initialize();await client.list_tools()
    entries=await client.read_resource('mcpforunity://instances')
    data=json.loads(next(c.text for c in entries.contents if hasattr(c,'text')))
    matches=[i for i in data.get('instances',[]) if i.get('name')=='aevareth_monster']
    assert len(matches)==1, data
    await client.call_tool('set_active_instance',{'instance':matches[0]['id']})
    receipt={'activeScene':payload(await client.call_tool('manage_scene',{'action':'get_active'})),
     'errors':payload(await client.call_tool('read_console',{'action':'get','types':['error'],'count':'10','format':'json'}))}
    (Path(__file__).parent/'main-state-before-apply.json').write_text(json.dumps(receipt,indent=2))
    print(json.dumps(receipt['activeScene']))
asyncio.run(main())
