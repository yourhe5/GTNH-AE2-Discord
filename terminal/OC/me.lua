-- GTNH 2.9. Read-only by default. Explicit craft mode accepts local requests.
local c,term,event=require("component"),require("term"),require("event")
local gpu=c.gpu
local function clean(x) return tostring(x or ""):gsub("[%c]"," "):sub(1,90) end
local function whole(n) return string.format("%.0f",n) end
-- Read-only ME snapshots. The reader rejects incomplete files.
local computer=require("computer")
local nextStock=0
local stockState="Inventory waiting"
local function field(v)
  local s=tostring(v or ""):gsub("[%c]"," ")
  if #s>480 then error("Label too long") end
  return s
end
-- Explicit opt-in only. The local OC disk is the trust boundary.
local enabled=(...)=="craft"
local token,deadline,job,last,jobAt,cycle=nil,0,nil,nil,0,0
local function put(path,body)
 local f=assert(io.open(path,"w"));assert(f:write(body));assert(f:flush());f:close()
end
local function ack(code)
 put("/me-reply.txt","ME4 "..last.." "..code.."\n")
end
local function order()
 if not enabled then return end
 local now=computer.uptime()
 if job then
  if job.isComputing() then
   if now-jobAt>90 then ack("unknown");job=nil end
  else
   if job.hasFailed() then ack("failed")
   elseif job.isCanceled() then ack("cancelled")
   elseif job.isDone() then ack("done")
   else ack("started") end
   job=nil
  end
  return
 end
 if not token or now>deadline then
  cycle=cycle+1
  token=string.format("%d-%d-%d-%d",math.floor(os.time()),math.floor(now*1000),cycle,math.random(1,9999999))
  deadline=now+35
 end
 local path="/me-order-"..token..".txt"
 local f=io.open(path,"r")
 if not f then put("/me-ready.txt","ME4 "..token.."\n");return end
 local line=f:read(2049) or "";f:close()
 last=token;token=nil
 os.remove(path)
 put("/me-ready.txt","BUSY\n")
 local key,typ,id,meta,name,quantity=line:match("^ME4\t([%d%-]+)\t([IF])\t([^%c]+)\t(%d+)\t([^%c]+)\t(%d+)\n$")
 local amount=tonumber(quantity)
 if key~=last or not amount or amount<1 or amount>1000000000 or #line>2048 then ack("invalid");return end
 local me=assert(c.me_interface)
 local ok,recipe=pcall(function()
  local options=assert(me.getCraftables({name=id}))
  local found,count=nil,0
  for _,r in ipairs(options) do
   local x=r.getStack()
   local label=(x.label or x.displayName or x.name or ""):gsub("§[a-fA-F0-9klmnor]",""):gsub("^%s+",""):gsub("%s+$","")
   if x.name==id and label==name and tonumber(x.damage or x.metadata or 0)==tonumber(meta) then
    found=r; count=count+1
   end
  end
  if count==1 then return found end
 end)
 if not ok or not recipe then ack("ambiguous");return end
 ack("computing")
 local sent,status=pcall(function()return recipe.request(amount)end)
 if not sent or not status then ack("unknown");return end
 job=status;jobAt=now
end
local function details()
 local result={"CPU7"}
 local parts={}
 for i,x in ipairs(assert(c.me_interface.getCpus())) do
  if i>512 then break end
  local ok,out=false,nil
  if x.busy then ok,out=pcall(function()return x.cpu.finalOutput()end) end
  if not ok or type(out)~="table" then out={} end
  result[#result+1]=table.concat({"CPU "..i,"info",field(x.name),whole(x.storage or 0),whole(x.coprocessors or 0),x.busy and "1" or "0",field(out.label or out.name),whole(out.size or out.amount or 0)},"\t")
  if x.busy then
   for _,section in ipairs({"activeItems","pendingItems","storedItems"}) do
    local ok,items=pcall(function()return x.cpu[section]()end)
    if ok and type(items)=="table" then
     for j,v in ipairs(items) do
      if j>128 or #parts>=1500 then break end
      parts[#parts+1]=table.concat({"CPU "..i,section,field(v.label or v.name),whole(v.size or v.amount or 0)},"\t")
     end
    end
   end
  end
 end
 for _,l in ipairs(parts)do result[#result+1]=l end
 result[#result+1]="END"
 put("/me-cpu.tsv",table.concat(result,"\n").."\n")
end

local function export(file,me)
  local n=0
  local function row(t,x,id)
    if t~="C" and (x.type=="essentia" or x.stackType=="essentia" or x.isEssentia==true) then t="E" end
    local amount=tonumber(x.size or x.amount or x.count or x.stackSize)
    local label=x.label or x.displayName or x.name
    local craft=t~="E" and (x.isCraftable or x.craftable or x.isCraftingPattern)
    if not label or not amount or amount<0 then error("Invalid "..t.." record") end
    if t~="C" and amount==0 and not craft then return end
    n=n+1
    if n>100000 then error("Inventory too large") end
    assert(file:write(t,"\t",whole(amount),"\t",craft and "1" or "0","\t",field(label),"\t",field(id or x.name),"\t",field(x.damage or x.metadata or 0),"\n"))
    if n%160==0 then os.sleep(0) end
  end
  assert(file:write("ME1\n"))
  if me.allItems then
    local it=assert(me.allItems())
    for x in it do row("I",x) end
  else
    for _,x in ipairs(assert(me.getItemsInNetwork())) do row("I",x) end
  end
  for _,x in ipairs(assert(me.getFluidsInNetwork())) do row("F",x) end
  if me.getEssentiaInNetwork then
    local ok,all=pcall(me.getEssentiaInNetwork)
    if ok and type(all)=="table" then
      for key,v in pairs(all) do
        if type(v)=="number" then row("E",{name=tostring(key),size=v},"essentia:"..tostring(key))
        elseif type(v)=="table" and (v.name or v.label) and (v.size or v.amount) then row("E",v) end
      end
    end
  end
  for i,x in ipairs(assert(me.getCpus())) do
    if x.busy then
      local ok,out=pcall(function() return x.cpu.finalOutput() end)
      if ok and type(out)=="table" and (out.size or out.amount) then
        row("C",out,"CPU "..i)
      else
        row("C",{label="Output unavailable",size=0},"CPU "..i)
      end
    end
  end
  assert(file:write("END\t",tostring(n),"\n"))
  assert(file:flush())
  return n
end
local function snapshot()
  local me=assert(c.me_interface,"ME Interface unavailable")
  local f=assert(io.open("/me-stock.tsv","w"))
  local ok,n=pcall(export,f,me)
  local done,err=f:close()
  if not ok then error(n) end
  if done==false or err then error(err or "Disk full") end
  return n
end

local prev={}
local function scan()
  local cpus=assert(c.me_interface.getCpus())
  local list,nextState={},{}
  for i,x in ipairs(cpus) do
    local key=i..":"..(x.name or "")..":"..tostring(x.storage)
    nextState[key]={idle=not x.busy}
    if x.busy then
      local ok,item,why=pcall(function() return x.cpu.finalOutput() end)
      local name=ok and type(item)=="table" and (item.label or item.displayName or item.name)
      local size=name and tonumber(item.size)
      local label=name and clean(name) or (why=="No crafting monitor" and "No Crafting Monitor" or "Item unavailable")
      if size and size>0 then
        local old=prev[key]
        local initial
        if old and old.idle then initial=size
        elseif old and old.label==label and old.left and size<=old.left then initial=old.initial end
        nextState[key]={initial=initial,label=label,left=size}
        if initial then
          label=label.."  ~"..whole(initial-size).."/"..whole(initial).." ("..math.floor(100*(initial-size)/initial).."%)"
        else label=label.."  left "..whole(size) end
      end
      list[#list+1]="CPU "..i.."  "..label
    end
  end
  prev=nextState
  return #cpus,list
end
local function update()
  local good,total,jobs=pcall(scan)
  if not good then total,jobs=-1,{} prev={} end
  local data={"GTNH2",tostring(total)}
  for i=1,5 do data[#data+1]="-" end -- reserved GTNH2 fields
  for _,s in ipairs(jobs) do data[#data+1]=s end
  data[#data+1]="END"
  local file,err=io.open("/gtnh-status.txt","w")
  if file then
    -- OpenOS close() returns no value on success. Flush explicitly to catch I/O errors.
    local saved,why=file:write(table.concat(data,"\n").."\n")
    if saved then saved,why=file:flush() end
    local closed,closeErr=file:close()
    if not saved then err=why or "Write failed"
    elseif closed==false or closeErr then err=closeErr or "Close failed" end
  else
    err=err or "Open failed"
  end
  local w,h=gpu.getResolution()
  local function row(y,s,color)
    if y>h then return end
    gpu.setForeground(color or 0xE6EBF5)
    gpu.fill(1,y,w,1," ")
    gpu.set(2,y,s:sub(1,w-2))
  end
  row(1,"GTNH   /   AE2 CRAFTING      "..os.date("%H:%M:%S"),0xF8CB57)
  row(3,good and ("AE2   "..#jobs.." / "..total.." CPUs busy") or "Check ME Interface",0x79BDFF)
  for y=4,math.min(h-1,40) do row(y,jobs[y-3] or "") end
  row(h-1,stockState,0xC0CBDE)
  row(h,err and ("Disk error: "..err) or "gtnh-status.txt   /   Ctrl+C to stop",err and 0xFF6655 or 0x9BABB9)
  gpu.setForeground(0xFFFFFF)
end
term.clear()
pcall(function()put("/me-ready.txt","OFF\n")end)
local due=0
repeat
  if enabled then
   local ok,err=pcall(order)
   if not ok then print("Request error: "..tostring(err)) end
  end
  if computer.uptime()>=due then
  if computer.uptime()>=nextStock then
    local good,result=pcall(snapshot)
    stockState=good and ("ME saved: "..result.." rows") or ("ME error: "..tostring(result))
    nextStock=computer.uptime()+60
  end
  local ok,err=pcall(update)
  if not ok then print(tostring(err)) end
  pcall(details)
  due=computer.uptime()+10
  end
until event.pull(enabled and 2 or 10,"interrupted")
pcall(function()put("/me-ready.txt","OFF\n")end)
gpu.setForeground(0xFFFFFF)
term.clear()

