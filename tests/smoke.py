"""Build with ./build.ps1 -Fixture before running. No live client data."""
import json, os, sys, time
from datetime import timedelta
from datetime import datetime, timezone
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import uuid

def dump(data):
    return json.dumps(data, ensure_ascii=False)

def exercise(base):
    exe=base/'Fixture.exe'
    shutil.copy(Path(__file__).resolve().parents[1]/'dist/Fixture.exe',exe)
    home=base/'fixture'
    memory=home/'.codex/memories'
    memory.mkdir(parents=True)
    for name in ['MEMORY.md','memory_summary.md']:
        (memory/name).write_text('虚构摘要',encoding='utf8')
    os.environ['YIQIAO_TEST_PYTHON']=sys.executable
    shutil.copy(Path(__file__).with_name('mock.py'),home/'mock.py')
    mode=home/'mode'
    calls=home/'calls'
    status=home/'settings/status.txt'
    def advance():
        (home/'clock.txt').write_text((datetime.now(timezone.utc)+timedelta(hours=7)).isoformat())
    hooks=home/'.gemini/config/hooks.json'
    hooks.parent.mkdir(parents=True)
    original={'example':{'SessionStart':[{'type':'command','command':'example'}]}}
    hooks.write_text(dump(original),encoding='utf8')
    work=home/'共享 项目'
    other=home/'另一目录'/work.name
    def run(*args, event=None):
        return subprocess.run([exe,*args],input=dump(event).encode(),capture_output=True,
                              check=True,timeout=15).stdout.decode()
    def row(step,text,kind='USER_INPUT',role='USER_EXPLICIT'):
        return dump(dict(step_index=step,type=kind,source=role,content=text,
                         status='DONE',created_at='2026-01-01T00:00:00Z'))
    for platform in ['antigravity','antigravity-cli']:
        root=home/'.gemini'/platform
        root.mkdir()
        db=sqlite3.connect(root/'conversation_summaries.db')
        db.execute('create table conversation_summaries(conversation_id,workspace_uris,nesting_depth)')
        for paths in [[work],[other],[work,other],[]]:
            cid=str(uuid.uuid4())
            db.execute('insert into conversation_summaries values(?,?,0)',
                       (cid,dump([p.as_uri().replace(p.drive, p.drive[0]+'%3A') if platform=='antigravity' else p.as_uri() for p in paths])))
            log=root/'brain'/cid/'.system_generated/logs/transcript_full.jsonl'
            log.parent.mkdir(parents=True)
            body='验收批次' if paths==[work] else 'excluded'
            log.write_text('\n'.join([row(0,'<USER_REQUEST>'+body+'</USER_REQUEST><ADDITIONAL_METADATA>private'),
                                     row(1,'确认','PLANNER_RESPONSE','MODEL'),
                                     row(2,'api_key=private'),row(3,'private','TOOL','MODEL'),
                                     row(4,'[YIQIAO_MEMORY]private'),'']),encoding='utf8')
            if paths==[work]: target=log
        db.commit()
        db.close()
    def hook(*paths):return json.loads(run('hook',event={'workspacePaths':list(map(str,paths))}))
    def change(field,on):run('change',field,str(int(on)))
    def fail(*args):
        assert subprocess.run([exe,*args],capture_output=True,timeout=15).returncode!=0
    settings=home/'settings'
    cfg=settings/'settings.json'
    task=settings/'task.txt'
    def config():return json.loads(cfg.read_text(encoding='utf8'))
    resources=memory/'extensions/antigravity/resources'
    def files():return list(resources.glob('*.md'))
    def contents():return ''.join(p.read_text(encoding='utf8') for p in files())
    run('check')
    fail('enable-global')
    assert not hook() and not cfg.exists()
    assert not (memory.parent/'hooks.json').exists() and not (memory.parent/'config.toml').exists()
    fail('change','history','1')
    change('inject',True)
    assert not config()['Collect'] and not config()['History']
    assert not (memory.parent/'hooks.json').exists() and not (memory.parent/'config.toml').exists()
    assert hook(other)==hook(work,other)==hook()==hook(work)
    message=hook()['injectSteps'][0]['systemMessage']['systemMessage']
    assert all(value in message for value in ('虚构摘要','MEMORY.md','rollout_path','普通对话'))
    assert not json.loads(run('hook',event={'hookEventName':'Stop'}))
    run('sync')
    assert not task.exists() and not files()
    legacy=dict(Enabled=True,Inject=True,GlobalInjection=True,Timer=False,Projects=[],InstalledHook=config()['InstalledHook'])
    cfg.write_text(dump(legacy),encoding='utf8')
    assert not hook()
    run('migrate')
    assert not any(config()[k] for k in ['Inject','Collect','History'])
    assert config()['InstalledHook']==legacy['InstalledHook']
    codex=home/'.codex/hooks.json'
    prior={'hooks':{'SessionStart':[{'matcher':'^resume$','hooks':[{'type':'command','command':'echo original'}]}]}}
    codex.write_text(dump(prior))
    toml=home/'.codex/config.toml'
    original_toml=b'# existing settings\r\n[hooks.state.other]\r\nenabled = false\r\n'
    toml.write_bytes(original_toml)
    for issue in ('wrong','disabled','reject'):
        mode.write_text(issue)
        fail('change','collect','1')
        assert not config()['Collect'] and toml.read_bytes()==original_toml
        assert json.loads(codex.read_bytes())==prior
    mode.unlink()
    change('collect',True)
    assert toml.read_bytes().startswith(original_toml) and toml.read_bytes().count(b'trusted_hash')==1
    assert not config()['History'] and not config()['Inject']
    assert not task.exists()
    fail('change','minutes','15')
    groups=json.loads(codex.read_bytes())['hooks']['SessionStart']
    assert groups[:-1]==prior['hooks']['SessionStart'] and groups[-1]['matcher']=='^startup$'
    command=groups[-1]['hooks'][0]['command']
    def trigger(source):
        marker=settings/(source+'.txt')
        marker.unlink(missing_ok=True)
        status.unlink(missing_ok=True)
        if source=='agy':
            assert not hook()
        else:
            result=subprocess.run(command,shell=True,input=dump(dict(hook_event_name='SessionStart',source='startup')).encode(),capture_output=True,timeout=8)
            assert result.returncode==0 and json.loads(result.stdout)=={}
        for _ in range(150):
            if marker.exists() and status.exists():break
            time.sleep(.05)
        assert marker.exists() and status.exists(),source
        time.sleep(.2)
    for source in ('resume','fork','clear','compact'):
        assert json.loads(run('codex-hook',event=dict(hook_event_name='SessionStart',source=source)))=={}
    os.environ['YIQIAO_EXTRACTING']='1'
    run('codex-hook',event=dict(hook_event_name='SessionStart',source='startup'))
    del os.environ['YIQIAO_EXTRACTING']
    assert not (settings/'codex.txt').exists()
    trigger('codex')
    trigger('agy')
    run('sync')
    assert not files()
    def append(n,body):
        entry=json.loads(row(n,body))
        entry['created_at']=datetime.now(timezone.utc).isoformat()
        with target.open('a',encoding='utf8') as f:f.write(dump(entry)+'\n')
    append(6,'首次开启')
    change('collect',False)
    assert not task.exists()
    append(7,'停用中')
    run('sync')
    assert not files()
    change('collect',True)
    assert json.loads(codex.read_bytes())['hooks']['SessionStart']==groups
    append(8,'再次开启')
    trigger('agy')
    assert not files() and not calls.exists() and '待闲置或写完 1' in status.read_text(encoding='utf8')
    advance()
    for blocked in ['low','unknown','api','unsafe','denied','logout','persist','path','model','effort']:
        mode.write_text(blocked)
        fail('sync')
        assert not calls.exists() and not files()
    for bad in ['invalid','secret']:
        mode.write_text(bad)
        fail('sync')
        assert not files()
    mode.unlink()
    trigger('codex')
    assert 'Token 17' in status.read_text(encoding='utf8')
    assert len(files())==1 and '首次开启' in contents() and '再次开启' in contents() and '停用中' not in contents()
    change('history',True)
    assert len(files()) in (3,4)
    change('collect',False)
    run('sync')
    assert len(files()) in (3,4) and config()['History']
    change('collect',True)
    run('sync')
    assert len(files()) in (6,7)
    run('sync')
    assert len(files())==8 and '完成' in (settings/'history.txt').read_text(encoding='utf8')
    assert (settings/'total.txt').read_text()=='8'
    assert '停用中' in contents() and contents().count('首次开启')==1
    assert 'private' not in contents() and contents().count('确认')==8
    assert '(no workspace)' in contents() and ' | ' in contents()
    for item in files():
        assert Path(item.read_text(encoding='utf8').split('rollout_path=')[1].splitlines()[0]).is_file()
    run('sync')
    assert len(files())==8
    with target.open('a',encoding='utf8') as f:f.write(row(9,'新增')[:-1])
    run('sync')
    assert len(files())==8
    with target.open('a',encoding='utf8') as f:f.write('}\n')
    run('sync')
    assert len(files())==8 and '新增' in contents()
    target.write_text(row(9,'改写')+'\n',encoding='utf8')
    run('sync')
    assert len(files())==8 and '改写' in contents() and '新增' not in contents()
    (home/'clock.txt').unlink()
    n=calls.read_bytes()
    append(10,'无长期内容')
    run('sync')
    assert calls.read_bytes()==n and '待闲置或写完 1' in status.read_text(encoding='utf8')
    advance()
    mode.write_text('empty')
    run('sync')
    n=calls.read_bytes()
    assert '无可存内容 1' in status.read_text(encoding='utf8')
    run('sync')
    assert calls.read_bytes()==n
    mode.unlink()
    append(11,'中'*40000+'结尾标志')
    run('sync')
    assert '结尾标志' in contents() and '截断 1' in status.read_text(encoding='utf8')
    n=calls.read_bytes()
    run('sync')
    assert calls.read_bytes()==n
    assert any(json.loads(p.read_text(encoding='utf8')).get('_tokens')=='17' for p in (settings/'progress').glob('*.json'))
    previous=config()
    previous['Schema']=4
    previous['Timer']=True
    task.write_text('30')
    cfg.write_text(dump(previous),encoding='utf8')
    run('migrate')
    assert not task.exists() and not config()['Collect'] and not config()['History']
    change('inject',True)
    change('collect',False)
    assert hook() and not task.exists()
    run('check')
    summary=memory/'memory_summary.md'
    summary.write_text('开头'+'文🌳'*2500+'省略内容'+'水'*3000+'结尾',encoding='utf8')
    text=hook()['injectSteps'][0]['systemMessage']['systemMessage']
    assert '开头' in text and '结尾' in text and '省略内容' not in text and '�' not in text
    summary.unlink()
    assert '暂无摘要' in str(hook())
    (memory/'MEMORY.md').unlink()
    assert not hook()
    change('inject',False)
    assert not hook() and len(files())==8
    before=hooks.read_bytes()
    changed=json.loads(before)
    changed['yiqiao-codex-agy-bridge']={'other':True}
    hooks.write_text(dump(changed),encoding='utf8')
    fail('restore')
    assert json.loads(hooks.read_bytes())==changed and len(files())==8
    hooks.write_bytes(before)
    changedCodex=json.loads(codex.read_bytes())
    changedCodex['hooks']['SessionStart'][-1]['timeout']=42
    codex.write_text(dump(changedCodex))
    fail('restore')
    assert json.loads(codex.read_bytes())==changedCodex
    codex.write_text(dump(dict(hooks=dict(SessionStart=groups))))
    sample=files()[0]
    original_bytes=sample.read_bytes()
    sample.write_bytes(b'edited')
    fail('restore')
    assert sample.read_bytes()==b'edited'
    sample.write_bytes(original_bytes)
    foreign=resources/'other.md'
    foreign.write_bytes(b'other')
    run('restore')
    assert toml.read_bytes()==original_toml
    assert files()==[foreign] and target.exists() and not cfg.exists() and not task.exists()
    assert json.loads(hooks.read_bytes())==original and json.loads(codex.read_bytes())==prior
    foreign.unlink()
    run('restore')
    assert not resources.parent.exists() and not settings.exists()
    print('PASS: defaults off, scoped trust and rollback, dual SessionStart, no timer, no recursion, migration, switches, scope, periods, batching, resume, dedup, filters, updates, hook, safe restore')

with tempfile.TemporaryDirectory(prefix='Yiqiao test ') as tmp:
    exercise(Path(tmp))
