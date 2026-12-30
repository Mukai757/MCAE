const fs=require("node:fs"), assert=require("node:assert/strict"), vm=require("node:vm");
// Run on this repository's own gallery and test captures after packaging.
const path=require("node:path");
const html=fs.readFileSync(process.argv[2]||path.join(__dirname,"../Release/1.1.0/材质对比.html"),"utf8");
const shots=process.argv[3]||path.join(__dirname,"../BuildLogs/Shots");
assert.ok(!html.includes("@@")&&!html.includes('src="http'),"expected the self-contained gallery");
const template=fs.readFileSync(path.join(__dirname,"pack_gallery.html"),"utf8");
const controller=source=>source.match(/<script>\r?\n(.+?)<\/script>/s)[1].replace(/\r\n/g,"\n");
assert.ok(controller(template)===controller(html),"packaged script differs from the source template");
const refs = new Map();
const elem = tagName=>({
    tagName:tagName.toUpperCase(), children:[], dataset:{},style:{setProperty(k,x){this[k]=x;}},
    setAttribute(k,v){this[k]=v},append(child){this.children.push(child)},scrollIntoView(){},
});
html.replace(/<(\w+)[^>]* id="([^"]+)"[^>]*>/g,(m,tag,k)=>refs.set(k,elem(tag)));
const get=k=>refs.get(k);
get("slider").value="50";
get("frames").textContent=html.match(/id="frames" type="application\/json">(.+?)<\/script>/s)[1];
let keys;
const document={documentElement:elem("html"),getElementById:get,createElement:elem,createTextNode:text=>text,fullscreenEnabled:true,addEventListener:(name,fun)=>{if(name==="keydown")keys=fun;}};
vm.runInNewContext(controller(template),{document});
const frames=JSON.parse(get("frames").textContent);
assert.equal(get("styles").children.length,3);assert.equal(get("scenes").children.length,9);
const ids=["factory","classic","gemini"], scenes=["yard","machines","terminal","bays","drive","craft","hud","top","cut"];
for(let i=0;i<9;i++){
    get("scenes").children[i].onclick();
    for(let s=0;s<3;s++){
        get("styles").children[s].onclick();
        assert.ok(get("rightImg").src===frames[i][s]);
        assert.ok(fs.readFileSync(shots+"/pack-"+scenes[i]+"-"+ids[s]+".png").equals(Buffer.from(frames[i][s].split(",")[1],"base64")));
        get("toggle").onclick();
        assert.equal(get("stage").dataset.pair,"yes");
        assert.ok(get("leftImg").src!==get("rightImg").src);
        get("slider").value="72";get("slider").oninput();
        assert.equal(get("stage").style["--p"],"72%");
        get("left").onchange({target:{value:""+s}});
        assert.ok(get("leftImg").src!==get("rightImg").src);
        get("toggle").onclick();assert.equal(get("stage").style["--p"],"0%");
    }
}
const press=k=>keys({key:k,target:elem("body"),preventDefault(){}});
press("ArrowRight");press("2");assert.ok(get("rightImg").src===frames[0][1]);press("ArrowLeft");press("3");assert.ok(get("rightImg").src===frames[8][2]);
console.log("PASS 27 frames, comparison, slider, alternate selection, number keys and scene wraparound");
