"""Offline dual trigger and native cooldown regression. Run after build.ps1 -Fixture."""
from datetime import datetime, timezone
from pathlib import Path
import hashlib, json, os, shutil, sqlite3, subprocess, sys, tempfile, uuid

def service(home):
    settings = home/'settings'
    for line in sys.stdin.buffer:
        req = json.loads(line)
        method, args = req['method'], req['params']
        with (home/'rpc').open('a') as log:
            print(method, file=log)
        if method == 'initialized':
            continue
        if method == 'initialize':
            result = dict(codexHome=str(home/'.codex'))
        elif method == 'config/read':
            result = dict(config=dict(features=dict(memories=True), memories=dict(max_rollouts_per_startup=0)))
        elif method == 'account/read':
            result = dict(account=dict(type='chatgpt'))
        elif method == 'account/rateLimits/read':
            result = dict(rateLimits=dict(primary=dict(usedPercent=76 if (home/'low').exists() else 20)))
        elif method == 'thread/start':
            assert not args['ephemeral']
            tid = str(uuid.uuid4())
            result = dict(thread=dict(id=tid,ephemeral=False),model=args['model'],modelProvider='openai')
        elif method == 'turn/start':
            assert args['threadId'] == tid
            content = args['input']
            assert content[0]['text'].startswith('Yiqiao memory check ')
            (home/'saved').write_text(json.dumps([tid,content]))
            with sqlite3.connect(home/'.codex/memories_1.sqlite') as db:
                db.execute("update jobs set status='done',started_at=2000021600,finished_at=2000021650")
            print(json.dumps(dict(id=req['id'],result=dict(turn=dict(id='fake')))),flush=True)
            print(json.dumps(dict(method='turn/completed',params=dict(threadId=tid))),flush=True)
            continue
        elif method == 'thread/read':
            tid,content = json.loads((home/'saved').read_text())
            if (home/'tampered').exists():
                content[0]['text']='different message'
            result = dict(thread=dict(id=tid,turns=[dict(items=[dict(type='userMessage',content=content)])]))
        elif method == 'thread/delete':
            assert args['threadId']==tid and not (home/'tampered').exists()
            result = {}
        else:
            raise ValueError(method)
        print(json.dumps(dict(id=req['id'],result=result)),flush=True)

def check(root):
    exe=root/'Fixture.exe'
    shutil.copy(Path(__file__).resolve().parents[1]/'dist/Fixture.exe',exe)
    home=root/'fixture'
    data=home/'settings'
    data.mkdir(parents=True)
    shutil.copy(__file__,home/'mock.py')
    mem=home/'.codex/memories'
    mem.mkdir(parents=True)
    (data/'settings.json').write_text(json.dumps(dict(Schema=5,Collect=True,Periods=[dict(Start=1)])))
    def run(source,seconds):
        (home/'clock.txt').write_text(datetime.fromtimestamp(seconds,timezone.utc).isoformat())
        subprocess.run([exe,'background',source],env=dict(os.environ,YIQIAO_TEST_PYTHON=sys.executable),timeout=12,check=True)
        return json.loads((data/'stats.json').read_bytes())['consolidation']
    t=2000000000
    run('agy',t)
    res=mem/'extensions/antigravity/resources'
    res.mkdir()
    body=b'fictional test data'
    name='2033-05-18T03-33-21-antigravity-cli-'+str(uuid.uuid4())+'-'+hashlib.sha256(body).hexdigest().upper()[:24]+'.md'
    (res/name).write_bytes(body)
    os.utime(res/name,(t+1,t+1))
    assert '无法确认' in run('codex',t+2)
    db=sqlite3.connect(home/'.codex/memories_1.sqlite')
    db.execute('create table jobs(kind,job_key,status,started_at,finished_at,retry_at,lease_until,last_error)')
    db.execute("insert into jobs values('memory_consolidate_global','global','pending',?,?,null,null,null)",(t-30,t))
    db.commit()
    for source in ('agy','codex'):
        assert '冷却' in run(source,t+21599)
    db.execute("update jobs set status='running',lease_until=?",(t+22000,))
    db.commit()
    assert '进行中' in run('agy',t+21600)
    db.execute("update jobs set status='pending',retry_at=?",(t+22000,))
    db.commit()
    assert '重试' in run('codex',t+21600)
    assert not (home/'rpc').exists()
    db.execute('update jobs set retry_at=null')
    db.commit()
    (home/'low').touch()
    assert '25%' in run('agy',t+21600)
    (home/'low').unlink()
    assert 'thread/start' not in (home/'rpc').read_text()
    (home/'tampered').touch()
    assert '归属' in run('codex',t+21600)
    assert (data/'helper.json').exists() and 'thread/delete' not in (home/'rpc').read_text()
    (home/'tampered').unlink()
    assert '已完成' in run('agy',t+21700)
    assert not (data/'helper.json').exists()
    assert '已完成' in run('codex',t+50000)
    log=(home/'rpc').read_text()
    assert log.count('thread/start')==log.count('thread/delete')==1
    db.close()
    print('PASS: both triggers, 21599/21600, running, retry, unavailable, quota, ownership, recovery, no repeat')

if Path(__file__).name=='mock.py':
    service(Path(__file__).resolve().parent)
else:
    with tempfile.TemporaryDirectory() as d:
        check(Path(d))
