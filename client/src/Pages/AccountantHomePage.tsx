import {PageShell} from "../Components/PageShell.tsx";
import {TileGrid} from "../Components/TileGrid.tsx";
import {CalIcon, CheckIcon} from "../Components/Icons.tsx";

export function AccountantHomePage() {
    return (
        <PageShell
            title="Overblik"
            subtitle="Godkendelse af ferie"
            intro="Fra overblikket kan du nemt navigere mellem de forskellige funktioner."
        >
            <TileGrid
                tiles={[
                    {
                        to: "/godkend-anmodninger",
                        title: "Godkend anmodninger",
                        sub: "Behandl ferieanmodninger, annulleringer og overførsler",
                        icon: <CheckIcon size={52} stroke={0.9}/>,
                        accent: true,
                    },
                    {
                        to: "/registrer-feriehindring",
                        title: "Registrer feriehindring",
                        sub: "Registrer sygdom eller andre feriehindringer",
                        icon: <CheckIcon size={52} stroke={0.9}/>,
                    },
                    {
                        to: "/kalender",
                        title: "Fælles kalender",
                        sub: "Se hvem der har ferie og fravær",
                        icon: <CalIcon size={52} stroke={0.9}/>,
                    },
                    {
                        to: "/revisionslog",
                        title: "Audit Log",
                        sub: "Se hvem der har godkendt hvilke anmodninger",
                        icon: <CalIcon size={52} stroke={0.9}/>,
                    },
                ]}
            />
        </PageShell>
    );
}

export default AccountantHomePage;