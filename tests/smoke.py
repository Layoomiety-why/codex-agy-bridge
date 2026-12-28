"""Build with ./build.ps1 -Fixture before running. No live client data."""
import json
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
    fail('change','history','1')
    change('inject',True)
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
    change('collect',True)
    assert task.read_text()=='30' and not hook()
    change('minutes',15)
    assert task.read_text()=='15'
    run('sync')
    assert not files()
    def append(n,body):
        entry=json.loads(row(n,body))
        entry['created_at']=datetime.now(timezone.utc).isoformat()
        with target.open('a',encoding='utf8') as f:f.write(dump(entry)+'\n')
    append(6,'首次开启')
    change('collect',False)
    assert task.read_text()=='disabled'
    append(7,'停用中')
    run('sync')
    assert not files()
    change('collect',True)
    append(8,'再次开启')
    run('sync')
    assert len(files())==1 and '首次开启' in contents() and '再次开启' in contents() and '停用中' not in contents()
    change('history',True)
    assert len(files())==4
    change('collect',False)
    run('sync')
    assert len(files())==4 and config()['History']
    change('collect',True)
    run('sync')
    assert len(files())==7
    run('sync')
    assert len(files())==9 and '完成' in (settings/'history.txt').read_text(encoding='utf8')
    assert (settings/'total.txt').read_text()=='8'
    assert '停用中' in contents() and contents().count('首次开启')==1
    assert 'private' not in contents() and contents().count('确认')==8
    assert '(no workspace)' in contents() and ' | ' in contents()
    for item in files():
        assert Path(item.read_text(encoding='utf8').split('rollout_path=')[1].splitlines()[0]).is_file()
    run('sync')
    assert len(files())==9
    with target.open('a',encoding='utf8') as f:f.write(row(9,'新增')[:-1])
    run('sync')
    assert len(files())==9
    with target.open('a',encoding='utf8') as f:f.write('}\n')
    run('sync')
    assert len(files())==10
    target.write_text(row(9,'改写')+'\n',encoding='utf8')
    run('sync')
    assert len(files())==11
    change('inject',True)
    change('collect',False)
    assert hook() and task.read_text()=='disabled'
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
    assert not hook() and len(files())==11
    before=hooks.read_bytes()
    changed=json.loads(before)
    changed['yiqiao-codex-agy-bridge']={'other':True}
    hooks.write_text(dump(changed),encoding='utf8')
    fail('restore')
    assert json.loads(hooks.read_bytes())==changed and len(files())==11
    hooks.write_bytes(before)
    sample=files()[0]
    original_bytes=sample.read_bytes()
    sample.write_bytes(b'edited')
    fail('restore')
    assert sample.read_bytes()==b'edited'
    sample.write_bytes(original_bytes)
    foreign=resources/'other.md'
    foreign.write_bytes(b'other')
    run('restore')
    assert files()==[foreign] and target.exists() and not cfg.exists() and not task.exists()
    assert json.loads(hooks.read_bytes())==original
    foreign.unlink()
    run('restore')
    assert not resources.parent.exists() and not settings.exists()
    print('PASS: migration, switches, scope, periods, batching, resume, dedup, filters, updates, hook, safe restore')

with tempfile.TemporaryDirectory(prefix='Yiqiao test ') as tmp:
    exercise(Path(tmp))
