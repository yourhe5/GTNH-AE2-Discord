local gpu={getResolution=function()return 60,18 end,setForeground=function()end,fill=function()end,set=function()end}
local t,step,calls=0,0,0
local x={label="Drive",name="ae2:drive",damage=42,isCraftable=true,size=0}
local recipe={getStack=function()return x end,request=function(n)
 assert(n==64);calls=calls+1
 return {isComputing=function()return false end,hasFailed=function()return false end,isCanceled=function()return false end,isDone=function()return false end}
end}
local function cpus()return {{busy=true,cpu={finalOutput=function()return x end,activeItems=function()return {x} end}}}end
local me={getCpus=cpus,getItemsInNetwork=function()return {x} end,getFluidsInNetwork=function()return {} end,getCraftables=function(f)
 assert(f.name==x.name)
 if step==5 then return {recipe,recipe} end
 return {recipe}
end}
local store={}
local original=io.open
local rm=os.remove
io.open=function(path,mode)
 if mode=="r" then
  if not store[path] then return nil end
  return {read=function(_,n)return store[path]:sub(1,n)end,close=function()end}
 end
 store[path]=""
 return {write=function(self,...)store[path]=store[path]..table.concat({...});return self end,flush=function()return true end,close=function()end}
end
os.remove=function(p)store[p]=nil;return true end
local function send(key,amount)
 store["/me-order-"..key..".txt"]="ME4\t"..key.."\tI\tae2:drive\t42\tDrive\t"..amount.."\n"
end
local previous
local function pull()
 step=step+1;t=t+2
 local key=(store["/me-ready.txt"] or ""):match("^ME4 ([%d%-]+)")
 local reply=store["/me-reply.txt"] or ""
 if step==1 then
  assert(key);previous=key;send(key,64);assert(store["/me-cpu.tsv"]:find("activeItems"))
 elseif step==2 then assert(calls==1 and reply:find("computing"));send(previous,64)
 elseif step==3 then assert(reply:find("started"))
 elseif step==4 then assert(key and key~=previous);send(key,0)
 elseif step==5 then assert(reply:find("invalid"));me.getCraftables=function()return {recipe,recipe} end
 elseif step==6 then send(key,64)
 elseif step==7 then assert(reply:find("ambiguous"));return true end
end
package.preload.component=function()return {gpu=gpu,me_interface=me}end
package.preload.computer=function()return {uptime=function()return t end}end
package.preload.term=function()return {clear=function()end}end
package.preload.event=function()return {pull=pull}end
assert(loadfile("../OC/me.lua"))("craft")
assert(calls==1 and store["/me-ready.txt"]=="OFF\n")
io.open=original;os.remove=rm
print("PASS crafting, CPU details, stale replay, invalid amount, ambiguous pattern")
