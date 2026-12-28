"""Build with ./build.ps1 -Fixture before running. No live client data."""
import json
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
    run('check')
    run('future',str(work))
    run('sync')
    resources=memory/'extensions/antigravity/resources'
    def files():return list(resources.glob('*.md'))
    assert not files()
    run('enable',str(work))
    run('sync')
    assert len(files())==2
    for item in files():
        content=item.read_text(encoding='utf8')
        assert '验收批次' in content and '确认' in content
        assert 'private' not in content and 'excluded' not in content
        assert Path(content.split('rollout_path=')[1].splitlines()[0]).is_file()
    run('sync')
    assert len(files())==2
    with target.open('a',encoding='utf8') as f:f.write(row(5,'新增')[:-1])
    run('sync')
    assert len(files())==2
    with target.open('a',encoding='utf8') as f:f.write('}'+'\n')
    run('sync')
    assert len(files())==3
    target.write_text(row(5,'改写')+'\n',encoding='utf8')
    run('sync')
    assert len(files())==4
    def hook(*paths):return json.loads(run('hook',event={'workspacePaths':list(map(str,paths))}))
    assert hook(other)==hook(work,other)==hook()==hook(work)
    message=hook()['injectSteps'][0]['systemMessage']['systemMessage']
    assert all(value in message for value in ('虚构摘要','MEMORY.md','rollout_path','普通对话'))
    assert not json.loads(run('hook',event={'hookEventName':'Stop'}))
    cfg=home/'settings/settings.json'
    data=json.loads(cfg.read_text(encoding='utf8'))
    data['Enabled']=False
    cfg.write_text(dump(data),encoding='utf8')
    assert not hook(work)
    run('disable')
    assert json.loads(hooks.read_text(encoding='utf8'))==original and not hook(work)
    run('enable-global')
    run('check')
    run('sync')
    data=json.loads(cfg.read_text(encoding='utf8'))
    assert data['Projects']==[] and not data['Timer'] and data['GlobalInjection']
    assert len(files())==4
    assert hook()==hook(other)==json.loads(run('hook',event={'hookEventName':'SessionStart'}))
    summary=memory/'memory_summary.md'
    summary.write_text('开头'+'文🌳'*2500+'省略内容'+'水'*3000+'结尾',encoding='utf8')
    text=hook()['injectSteps'][0]['systemMessage']['systemMessage']
    assert '开头' in text and '结尾' in text and '省略内容' not in text and '�' not in text
    summary.unlink()
    assert '暂无摘要' in str(hook())
    (memory/'MEMORY.md').unlink()
    assert not hook()
    run('disable')
    assert json.loads(hooks.read_text(encoding='utf8'))==original
    print('PASS: UI, scope, history, metadata, filtering, paths, dedup, partial line, edit, hook, pause, removal')

with tempfile.TemporaryDirectory(prefix='Yiqiao test ') as tmp:
    exercise(Path(tmp))
