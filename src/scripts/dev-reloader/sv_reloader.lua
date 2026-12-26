local currentResource = GetCurrentResourceName()
local lastStamp = LoadResourceFile(currentResource, 'reload.stamp') or ''

local function splitComma(str)
    local items = {}
    for part in string.gmatch(str, '([^,]+)') do
        local trimmed = part:match('^%s*(.-)%s*$')
        if trimmed ~= '' then
            table.insert(items, trimmed)
        end
    end
    return items
end

Citizen.CreateThread(function()
    print('^2[dev_reloader] Watching for dev builds (no server restart needed).^7')

    while true do
        Citizen.Wait(500)

        local stamp = LoadResourceFile(currentResource, 'reload.stamp')
        if stamp and stamp ~= '' and stamp ~= lastStamp then
            lastStamp = stamp

            local payload = stamp:match('^[^|]*|(.*)$') or ''
            local resources = splitComma(payload)

            print('^3[dev_reloader] Build detected -> refreshing resources...^7')
            ExecuteCommand('refresh')
            Citizen.Wait(150)

            for _, res in ipairs(resources) do
                if res ~= currentResource then
                    local state = GetResourceState(res)
                    if state == 'started' or state == 'starting' then
                        print('^3[dev_reloader] Restarting resource: ' .. res .. '^7')
                        ExecuteCommand('restart ' .. res)
                    else
                        print('^3[dev_reloader] Ensuring resource: ' .. res .. '^7')
                        ExecuteCommand('ensure ' .. res)
                    end
                end
            end
        end
    end
end)
