using OpsMind.Api;

if (OperatorCommands.IsCommand(args))
{
    return await OperatorCommands.RunAsync(args, OperatorCommands.ReadPassword, Console.Out, Console.Error);
}

await ApiHost.Build(args).RunAsync();
return 0;
