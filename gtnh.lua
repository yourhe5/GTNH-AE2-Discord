-- OpenOS, GTNH 2.9. Read only. No Discord credentials or external network calls.
local c,term,event=require("component"),require("term"),require("event")
local gpu=c.gpu
local function clean(x) return tostring(x or ""):gsub("[%c]"," "):sub(1,90) end
local function whole(n) return string.format("%.0f",n) end
local function short(n)
  for _,v in ipairs{{1e15,"P"},{1e12,"T"},{1e9,"G"},{1e6,"M"},{1e3,"k"}} do
    if math.abs(n)>=v[1] then return string.format("%.2f%s",n/v[1],v[2]) end
  end
  return whole(n)
end
local function meter()
  local found
  for a in c.list("gt_machine",true) do
    local gt=c.proxy(a)
    local ok,info=pcall(function() return gt.getSensorInformation() end)
    if ok and type(info)=="table" then
      local v={}
      for _,line in pairs(info) do
        local key,number=tostring(line):match("lapotronic_super_capacitor%.([%w_%.]+)[^%d]+([%d,]+)")
        if key then v[key]=tonumber((number:gsub(",",""))) end
      end
      if v.total_capacity then
        if found then error("Multiple LSCs") end
        local cap=tonumber(gt.getEUCapacity())
        local stored=tonumber(gt.getStoredEU())
        if not cap or cap<=0 or not stored or stored<0 or stored>cap then error("Invalid EU") end
        found={stored,cap,v["avg_eu_in.min5"] or v.avg_eu_in_min5,v["avg_eu_out.min5"] or v.avg_eu_out_min5,v.passive_loss}
      end
    end
  end
  return found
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
  local ok,p=pcall(meter)
  if not ok then p=nil end
  local good,total,jobs=pcall(scan)
  if not good then total,jobs=-1,{} prev={} end
  local data={"GTNH2",tostring(total)}
  for i=1,5 do data[#data+1]=p and p[i] and whole(p[i]) or "-" end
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
  row(1,"GTNH   /   POWER + CRAFTING      "..os.date("%H:%M:%S"),0xF8CB57)
  if p then
    local fraction=p[1]/p[2]
    local color=fraction<=0.1 and 0xFF6655 or fraction<=0.2 and 0xFFBD50 or 0x66DFAC
    row(3,string.format("LSC   %.2f%%    %s / %s EU",fraction*100,short(p[1]),short(p[2])),color)
    local n=math.min(w-4,54)
    row(4,string.rep("#",math.floor(n*fraction))..string.rep("-",n-math.floor(n*fraction)),color)
    row(5,p[3] and p[4] and ("5m    IN "..short(p[3]).."    OUT "..short(p[4]).." EU/t") or "5m averages unavailable")
  else
    row(3,"Check LSC adapter / sensor data",0xFF7655)
    row(4,"") row(5,"")
  end
  row(7,good and ("AE2   "..#jobs.." / "..total.." CPUs busy") or "Check ME Interface",0x79BDFF)
  for y=8,math.min(h-1,40) do row(y,jobs[y-7] or "") end
  row(h,err and ("Disk error: "..err) or "gtnh-status.txt   /   Ctrl+C to stop",err and 0xFF6655 or 0x9BABB9)
  gpu.setForeground(0xFFFFFF)
end
term.clear()
repeat
  local ok,err=pcall(update)
  if not ok then print(tostring(err)) end
until event.pull(10,"interrupted")
gpu.setForeground(0xFFFFFF)
term.clear()
