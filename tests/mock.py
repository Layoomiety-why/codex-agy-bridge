"""Fixture-only stdio server. No network or live credentials."""
import json
import sys
from pathlib import Path
home=Path(__file__).resolve().parent
mode=(home/'mode').read_text() if (home/'mode').exists() else ''
def send(**obj):
    print(json.dumps(obj),flush=True)
def event(method,**params):
    send(method=method,params=dict(threadId='test',**params))
for line in sys.stdin.buffer:
    msg=json.loads(line)
    m=msg['method']
    a=msg['params']
    if m=='initialized':continue
    if m=='initialize':r=dict(codexHome=str(home/'.codex'))
    elif m=='hooks/list':
        hookfile=home/'.codex/hooks.json'
        groups=json.loads(hookfile.read_bytes())['hooks']['SessionStart']
        i,group=next((i,g) for i,g in enumerate(groups) if ' codex-hook' in g['hooks'][0]['command'])
        conf=home/'.codex/config.toml'
        trusted=conf.exists() and '# Yiqiao SessionStart' in conf.read_text()
        entry=dict(key=str(hookfile)+f':session_start:{i}:0',sourcePath=str(hookfile),source='user',
            currentHash='sha256:'+'1'*64,matcher=group['matcher'],eventName='sessionStart',
            handlerType='command',timeoutSec=10,isManaged=False,enabled=mode!='disabled',
            command=group['hooks'][0]['command'] if mode!='wrong' else 'other',
            trustStatus='trusted' if trusted and mode!='reject' else 'untrusted')
        entry['async']=False
        r=dict(data=[dict(errors=[],hooks=[entry])])
    elif m=='config/read':r=dict(config={})
    elif m=='account/read':r=dict(account=None if mode=='logout' else dict(type='apiKey' if mode=='api' else 'chatgpt'))
    elif m=='account/rateLimits/read':
        r=dict(rateLimits=dict(primary=dict(usedPercent=75),secondary=dict(usedPercent=76 if mode=='low' else 4)))
        if mode=='unknown':r={}
        if mode=='denied':r['ordinaryUsageAllowed']=False
    elif m=='thread/start':
        assert a['isolatedDynamicTools'] and a['ephemeral'] and a['environments']==a['dynamicTools']==[]
        assert 'Memory Writing Agent' in a['developerInstructions'] and a['baseInstructions']
        assert a['model']=='gpt-6-luna' and a['config']['model_reasoning_effort']=='low'
        assert a['allowProviderModelFallback'] is False
        r=dict(model='other' if mode=='model' else a['model'],reasoningEffort='high' if mode=='effort' else 'low',
               modelProvider='openai',isolatedDynamicTools=mode!='unsafe',thread=dict(ephemeral=mode!='persist',path='unexpected' if mode=='path' else None,id='test'))
    elif m=='turn/start':
        assert a['effort']=='low'
        text=a['input'][0]['text']
        assert '{{ rollout_contents }}' not in text and 'private' not in text
        with (home/'calls').open('a') as f:f.write('1\n')
        rows=[json.loads(x) for x in text.splitlines() if x.startswith('{')]
        value=dict(raw_memory=' / '.join(x['content'] for x in rows),rollout_summary='fixture-summary',rollout_slug='test')
        if mode=='empty':value=dict.fromkeys(value,'')
        if mode=='invalid':value={}
        if mode=='secret':value['raw_memory']='api_key=private'
        send(id=msg['id'],result=dict(turn=dict(id='turn')))
        event('item/completed',item=dict(type='agentMessage',text=json.dumps(value)))
        event('thread/tokenUsage/updated',tokenUsage=dict(total=dict(totalTokens=17)))
        event('turn/completed',turn=dict(id='turn',status='completed'))
        continue
    else:raise ValueError(m)
    send(id=msg['id'],result=r)
