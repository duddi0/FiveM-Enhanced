fx_version 'cerulean'
game 'gta5'

author 'FiveM Enhanced Dev'
description 'Core C# resource (.NET 10) with React NUI'
version '1.0.0'

ui_page 'nui/index.html'

server_script 'server/Core.Server.dll'
client_script 'client/Core.Client.dll'

files {
    'client/*.dll',
    'nui/**/*'
}
