const assert = require('node:assert/strict');
const fs = require('node:fs'), vm = require('node:vm');
const html = fs.readFileSync(__dirname+'/ProfileBuilder.html','utf8');
const ctx = {}; vm.runInNewContext(html.match(/<script id="policy">([\s\S]*?)<\/script>/)[1],ctx);
const build = ctx.build, p='Pilot.Tray_0123456789abc', k='Printers-Pilot', a=String.raw`\\print.example\Queue A`, b=String.raw`\\other.example\Queue B`;
const uri = branch => `./User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/${branch}/${p}/AppSettingPolicy/${k}`;
const normal = build(p,k,a+'\r\n'+b); assert.equal(normal.value,a+'\n'+b); assert.equal(normal.uri,uri('nonStore'));
assert.equal(build(p,k,a,'AppStore').uri,uri('AppStore'));
assert.equal(build('PrintTray_ngptde13qw5qe',k,a).uri, './User/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/nonStore/PrintTray_ngptde13qw5qe/AppSettingPolicy/Printers-Pilot');
assert.ok(build(p,'printers-a',a).uri.endsWith('/printers-a'));
for(const pfn of ['Pilot.Tray_0123456789abi','Pilot.Tray_0123456789abl','Pilot.Tray_0123456789abo','Pilot.Tray_0123456789abu',
 'LPT1_0123456789abc','CoN.Demo_0123456789abc','xn--example_0123456789abc','Any.Xn--test_0123456789abc','Name._0123456789abc',
 'Pilot.Tray_1.4.0.0_x64__0123456789abc','Pilot.Tray_0123456789abc/other']) assert.throws(()=>build(pfn,k,a));
assert.ok(build(p.toUpperCase(),k,a).uri.includes('/'+p.toUpperCase()+'/'));

for (const key of ['Printers-Remove','Printers-remove-Staff','Printers-ReMoVe.Pilot','Printers-RemoveAll']) assert.throws(()=>build(p,key,a),/Remove/i);
assert.throws(()=>build('',k,a,'AppStore')); assert.throws(()=>build(p,'Printers-../x',a)); assert.throws(()=>build(p,k,a,'Store'));
for(const text of ['', 'server\n'+a, a+'\n'+a.toLowerCase(),a+' ',a+'\\extra',a+'?',String.raw`\\localhost\NUL`,String.raw`\\a..b\q`,String.raw`\\.\pipe`,a+'$', a+'é', a+'x'.repeat(129), '[]']) assert.throws(()=>build(p,k,text));
assert.equal(build(p,k,a+'\r\r'+b+'\r').value,a+'\n'+b);
assert.match(html,/<select id="branch"[^>]*>\s*<option value="nonStore" selected/);
// Run the actual UI handlers, including the safety reset on channel changes.
const controls = Object.fromEntries([...html.matchAll(/\bid="(\w+)"/g)].map(([,id])=>[id,{value:'', addEventListener(event,fn){this[event]=fn;}}]));
ctx.document={getElementById:id=>controls[id]}; vm.runInNewContext(html.match(/<\/script><script>([\s\S]*?)<\/script>/)[1],ctx);
Object.assign(controls.pfn,{value:p}); controls.key.value=k; controls.qs.value=a+'\n'+b;
controls.branch.value='nonStore'; controls.gen.onclick(); assert.equal(controls.val.value,a+'\n'+b);
controls.branch.value='AppStore'; controls.branch.change(); assert.equal(controls.pfn.value,''); assert.equal(controls.uri.value,''); assert.equal(controls.val.value,'');
controls.gen.onclick(); assert.match(controls.msg.textContent,/package family name/); assert.equal(controls.uri.value,'');
controls.pfn.value=p; controls.gen.onclick(); assert.equal(controls.uri.value,uri('AppStore')); controls.qs.input(); assert.equal(controls.val.value,'');
// Emit only the real Generate handler's two visible fields for the adapter integration test.
if (process.argv.includes('--emit-contract')) {
 const fields=[];
 for (const [branch,key,text] of [['nonStore','Printers-Pilot',a+'\r\n'+b],['AppStore','Printers-Add-Staff',b]]) {
   controls.branch.value=branch; controls.branch.change(); controls.pfn.value=p;
   controls.key.value=key; controls.qs.value=text; controls.gen.onclick();
   fields.push({uri:controls.uri.value,value:controls.val.value});
 }
 console.log(JSON.stringify(fields));
} else console.log('Builder checks passed.');
