const { contextBridge } = require('electron');

const configuredArgument = process.argv.find(argument =>
  argument.startsWith('--churchmanager-api-url=')
);

const apiUrl = configuredArgument
  ? configuredArgument.substring('--churchmanager-api-url='.length)
  : '';

contextBridge.exposeInMainWorld('churchManagerDesktop', Object.freeze({ apiUrl }));
